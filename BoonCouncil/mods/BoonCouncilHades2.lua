-- Experimental; import after native scripts. No changes if file IO is unavailable.
local game = "2"
local dir = "C:/BoonCouncil/exchange/"
local active, serial = nil, 0
local function write(name,s)
 if not io or not io.open then return false end
 local f=io.open(dir..name,"w"); if not f then return false end
 f:write(s); f:close(); return true
end
local function q(s) return '"'..tostring(s or ""):gsub('\\','\\\\'):gsub('"','\\"'):gsub('[%c]',' ')..'"' end
local function cancel()
 if active then write("ack.json",'{"id":'..q(active)..',"applied":false}'); active=nil end
end
local function capture(screen)
 if not screen or not screen.Components or not os or not os.time then return end
 local buttons, choices={},{}
 for i=1,10 do
  local b=screen.Components["PurchaseButton"..i]
  local d=b and b.Data
  if d and d.Name and not d.Blocked and b.OnPressedFunctionName=="HandleUpgradeChoiceSelection" then
   buttons[#buttons+1]={button=b,key="PurchaseButton"..i}
   choices[#choices+1]='{"name":'..q(d.Name)..',"rarity":'..q(d.Rarity)..',"description":'..q(d.Description)..'}'
  end
 end
 if #buttons==0 then return end
 serial=serial+1
 local id=game.."-"..os.time().."-"..serial.."-"..tostring(buttons[1].button.Id)
 if not write("encounter.json",'{"id":'..q(id)..',"game":'..q(game)..',"duration":30,"choices":['..table.concat(choices,",")..']}') then return end
 active=id
 thread(function()
  local deadline=os.time()+50
  while active==id and os.time()<deadline do
   wait(0.25)
   if active~=id then return end
   if not screen.KeepOpen or ScreenAnchors.ChoiceScreen~=screen or screen.ChoiceMade then break end
   local f=io.open(dir.."result.json","r")
   if f then
    local raw=f:read("*a");f:close()
    local rid=raw:match('"id"%s*:%s*"([%w%-]+)"')
    local n=tonumber(raw:match('"choice"%s*:%s*(%d+)'))
    local entry=n and buttons[n+1]
    if rid==id and entry and screen.Components[entry.key]==entry.button and not entry.button.Data.Blocked then
     active=nil
     local ok=pcall(HandleUpgradeChoiceSelection,screen,entry.button)
     write("ack.json",'{"id":'..q(id)..',"applied":'..tostring(ok and not screen.KeepOpen)..'}')
     return
    end
   end
  end
  if active==id then cancel() end
 end)
end
local original=CreateBoonLootButtons
if original then
 CreateBoonLootButtons=function(...)
  cancel()
  local first=select(1,...)
  original(...)
  capture(game=="1" and ScreenAnchors.ChoiceScreen or first)
 end
end
local close=CloseUpgradeChoiceScreen
if close then CloseUpgradeChoiceScreen=function(...) cancel();return close(...) end end
