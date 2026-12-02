using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
var b=WebApplication.CreateBuilder(args);
string Env(string k)=>Environment.GetEnvironmentVariable(k)??"";
var key=Env("BRIDGE_KEY");var channel=Env("CHANNEL_ID");var secret=Env("TWITCH_SECRET");var origin=Env("EXTENSION_ORIGIN");
if(key.Length<32||channel.Length==0||secret.Length==0||origin.Length==0)throw new Exception("Backend configuration required");
var signing=Convert.FromBase64String(secret);
b.Services.AddCors(o=>o.AddDefaultPolicy(p=>p.WithOrigins(origin).AllowAnyHeader().AllowAnyMethod()));
var app=b.Build();app.UseCors();var gate=new object();Poll? poll=null;
bool Bridge(HttpContext c)=>CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(c.Request.Headers["X-Bridge-Key"].ToString()),Encoding.UTF8.GetBytes(key));
byte[] Decode(string s)=>Convert.FromBase64String(s.Replace('-','+').Replace('_','/').PadRight((s.Length+3)/4*4,'='));
string? User(HttpContext c){try{var a=c.Request.Headers.Authorization.ToString().Split(' ');if(a.Length!=2||a[0]!="Bearer")return null;var t=a[1].Split('.');if(t.Length!=3)return null;using var h=JsonDocument.Parse(Decode(t[0]));if(h.RootElement.GetProperty("alg").GetString()!="HS256")return null;if(!CryptographicOperations.FixedTimeEquals(Decode(t[2]),HMACSHA256.HashData(signing,Encoding.ASCII.GetBytes(t[0]+"."+t[1]))))return null;using var d=JsonDocument.Parse(Decode(t[1]));var p=d.RootElement;if(p.GetProperty("exp").GetInt64()<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()||p.GetProperty("channel_id").GetString()!=channel)return null;if(p.GetProperty("role").GetString() is not ("viewer" or "moderator" or "broadcaster"))return null;return p.TryGetProperty("user_id",out var u)&&!string.IsNullOrEmpty(u.GetString())?u.GetString():null;}catch{return null;}}
object? State(string? user=null){if(poll==null)return null;var p=poll;var counts=Enumerable.Range(0,p.Choices.Length).Select(i=>p.Votes.Values.Count(v=>v==i)).ToArray();if(p.Status=="open"&&DateTimeOffset.UtcNow.ToUnixTimeSeconds()>=p.Ends){var tied=Enumerable.Range(0,counts.Length).Where(i=>counts[i]==counts.Max()).ToArray();p.Winner=p.Votes.Count==0?null:tied[RandomNumberGenerator.GetInt32(tied.Length)];p.Status="closed";}return new {p.Id,p.Game,p.Choices,p.Ends,p.Status,p.Winner,counts,myVote=user!=null&&p.Votes.TryGetValue(user,out var v)?(int?)v:null};}
IResult Vote(string user,VoteRequest v){State();if(poll==null||poll.Id!=v.Id||poll.Status!="open")return Results.Conflict();if(v.Choice<0||v.Choice>=poll.Choices.Length)return Results.BadRequest();poll.Votes[user]=v.Choice;return Results.Ok(new {ok=true});}
app.MapGet("/api/state",(HttpContext c)=>{var u=User(c);if(u==null)return Results.Unauthorized();lock(gate)return Results.Json(State(u));});
app.MapPost("/api/vote",(HttpContext c,VoteRequest v)=>{var u=User(c);if(u==null)return Results.Unauthorized();lock(gate)return Vote(u,v);});
app.MapGet("/bridge/state",(HttpContext c)=>{if(!Bridge(c))return Results.Unauthorized();lock(gate)return Results.Json(State());});
app.MapPost("/bridge/open",(HttpContext c,Encounter e)=>{if(!Bridge(c))return Results.Unauthorized();if(e.Choices==null||e.Choices.Length is <1 or >10||e.Duration is <5 or >120||e.Game is not ("1" or "2")||string.IsNullOrWhiteSpace(e.Id))return Results.BadRequest();lock(gate){if(poll?.Id!=e.Id)poll=new Poll(e.Id,e.Game,e.Choices,DateTimeOffset.UtcNow.ToUnixTimeSeconds()+e.Duration);return Results.Json(State());}});
app.MapPost("/bridge/finish",(HttpContext c,Ack a)=>{if(!Bridge(c))return Results.Unauthorized();lock(gate){if(poll?.Id!=a.Id)return Results.Conflict();poll.Status=a.Applied&&poll.Status=="closed"?"applied":"cancelled";return Results.Json(State());}});
app.MapPost("/bridge/chatvote",(HttpContext c,VoteRequest v)=>{if(!Bridge(c))return Results.Unauthorized();if(string.IsNullOrEmpty(v.User)||!v.User.All(char.IsAsciiDigit))return Results.BadRequest();lock(gate)return Vote(v.User,v);});
app.MapGet("/health",()=>Results.Ok(new {version="0.10"}));
app.Run();
record Choice(string Name,string Rarity,string Description);
record Encounter(string Id,string Game,int Duration,Choice[] Choices);
record VoteRequest(string Id,int Choice,string? User);
record Ack(string Id,bool Applied);
record Poll(string Id,string Game,Choice[] Choices,long Ends){public string Status="open";public int? Winner;public Dictionary<string,int> Votes=new();}