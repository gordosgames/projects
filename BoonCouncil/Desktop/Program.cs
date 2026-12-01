using Microsoft.Win32;
using System.Text.RegularExpressions;
ApplicationConfiguration.Initialize();
Application.Run(new Council());
class Council : Form {
 readonly Label status=new(){AutoSize=true};
 readonly ListBox choices=new(){Width=500,Height=120};
 readonly Label timer=new(){AutoSize=true};
 readonly System.Windows.Forms.Timer tick=new(){Interval=1000};
 int remaining; int[] votes=new int[3];
 public Council(){
 Text="Boon Council - diagnostic preview"; Width=600; Height=500;
 var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(15),AutoScroll=true}; Controls.Add(p);
 void Button(string name,Action action){var b=new Button{Text=name,AutoSize=true};b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};p.Controls.Add(b);}
 p.Controls.Add(new Label{Text="Diagnostic preview: no live game or Twitch connection",AutoSize=true});
 Button("Detect Steam games",Detect);p.Controls.Add(status);
 Button("Start simulated vote",()=>{votes=new int[3];remaining=30;choices.Items.Clear();choices.Items.AddRange(new object[]{"Example boon 1","Example boon 2","Example boon 3"});timer.Text="30 seconds";tick.Start();});
 p.Controls.Add(choices);Button("Cast test vote",()=>{if(remaining>0&&choices.SelectedIndex>=0)votes[choices.SelectedIndex]++;});p.Controls.Add(timer);
 tick.Tick+=(s,e)=>{if(--remaining<=0){tick.Stop();var tied=Enumerable.Range(0,3).Where(i=>votes[i]==votes.Max()).ToArray();timer.Text="Simulated winner: "+(tied[Random.Shared.Next(tied.Length)]+1);}else timer.Text=remaining+" seconds";};
 Detect();
 }
 void Detect(){var root=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null)?.ToString()??@"C:\Program Files (x86)\Steam";var libs=new HashSet<string>{root};var vdf=Path.Combine(root,"steamapps","libraryfolders.vdf");if(File.Exists(vdf))foreach(Match m in Regex.Matches(File.ReadAllText(vdf),"\"path\"\\s+\"([^\"]+)\""))libs.Add(m.Groups[1].Value.Replace("\\\\","\\"));var found=new List<string>();foreach(var l in libs)foreach(var id in new[]{"1145360","1145350"}){var f=Path.Combine(l,"steamapps",$"appmanifest_{id}.acf");if(!File.Exists(f))continue;var m=Regex.Match(File.ReadAllText(f),"\"installdir\"\\s+\"([^\"]+)\"");if(m.Success)found.Add(Path.Combine(l,"steamapps","common",m.Groups[1].Value));}status.Text=found.Count==0?"No Steam installations detected":string.Join(Environment.NewLine,found);}
}