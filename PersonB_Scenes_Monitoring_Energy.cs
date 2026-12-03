using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace SmartHome
{
    public interface ICommand
    {
        string Execute();
        void Undo();
    }

    public class SwitchCommand : ICommand
    {
        private Device device;
        private IControl control;
        private bool on, before;

        public SwitchCommand(Device device, IControl control, bool on)
        {
            this.device = device; this.control = control; this.on = on;
        }

        public string Execute() { before = device.IsOn; return control.Switch(on); }
        public void Undo() { device.Switch(before); }
    }

    public class Scene
    {
        public string Name, Time;
        public List<ICommand> Commands = new();
        public Scene(string name, string time) { Name = name; Time = time; }
    }

    public class SceneManager
    {
        public List<Scene> Scenes = new();
        private Stack<Scene> history = new();

        public string Run(string name)
        {
            Scene s = Scenes.FirstOrDefault(x => x.Name == name);
            if (s == null) return "Scene not found";
            foreach (ICommand c in s.Commands) c.Execute();
            history.Push(s);
            return "Scene '" + name + "' done";
        }

        public string UndoLast()
        {
            if (history.Count == 0) return "Nothing to undo";
            Scene s = history.Pop();
            for (int i = s.Commands.Count - 1; i >= 0; i--) s.Commands[i].Undo();
            return "Scene '" + s.Name + "' undone";
        }

        public string RunAt(string time)
        {
            Scene s = Scenes.FirstOrDefault(x => x.Time == time);
            return s == null ? "No scene at " + time : Run(s.Name);
        }
    }

    public class TemperatureRule
    {
        public int Limit = 28;
        public string SceneName = "Cool Down";

        public string Check(int temp, SceneManager scenes)
        {
            return temp >= Limit ? scenes.Run(SceneName) : "Temperature is fine";
        }
    }

    public class AlertObserver : IDeviceObserver
    {
        public List<string> Alerts = new();

        public void OnChanged(Device device, string what)
        {
            if (device.IsOn && device.Watts >= 1500)
                Alerts.Insert(0, "High power: " + device.Name + " (" + device.Watts + "W)");
        }
    }

    public class LogObserver : IDeviceObserver
    {
        public List<string> Log = new();

        public void OnChanged(Device device, string what)
        {
            Log.Insert(0, what);
            if (Log.Count > 8) Log.RemoveAt(8);
        }
    }

    public interface IEnergyPolicy
    {
        string Name { get; }
        bool ShouldTurnOff(Device d);
    }

    public class ComfortPolicy : IEnergyPolicy
    {
        public string Name { get { return "Comfort"; } }
        public bool ShouldTurnOff(Device d) { return false; }
    }

    public class EcoPolicy : IEnergyPolicy
    {
        public string Name { get { return "Eco"; } }
        public bool ShouldTurnOff(Device d) { return d.Watts >= 1500; }
    }

    public class NightPolicy : IEnergyPolicy
    {
        public string Name { get { return "Night"; } }
        public bool ShouldTurnOff(Device d) { return true; }
    }

    public class EnergyManager
    {
        public List<IEnergyPolicy> Policies = new() { new ComfortPolicy(), new EcoPolicy(), new NightPolicy() };
        public IEnergyPolicy Current;

        public EnergyManager() { Current = Policies[0]; }

        public string Apply(string name, List<Device> devices)
        {
            Current = Policies.FirstOrDefault(p => p.Name == name) ?? Current;
            foreach (Device d in devices.Where(d => d.IsOn && Current.ShouldTurnOff(d))) d.Switch(false);
            return "Policy: " + Current.Name;
        }

        public int TotalWatts(List<Device> devices) { return devices.Sum(d => d.CurrentWatts); }
        public double DailyKwh(List<Device> devices) { return TotalWatts(devices) * 8 / 1000.0; }
    }

    public class Program
    {
        public static void Main(string[] args)
        {
            Home home = new Home();
            SceneManager scenes = new SceneManager();
            TemperatureRule rule = new TemperatureRule();
            EnergyManager energy = new EnergyManager();
            AlertObserver alerts = new AlertObserver();
            LogObserver log = new LogObserver();
            string message = "Welcome";
            int temp = 24;
            string time = "08:00";

            foreach (Device d in home.Devices) { d.Observers.Add(alerts); d.Observers.Add(log); }
            User owner = home.Users[0];
            Scene night = new Scene("Good Night", "22:00");
            night.Commands.Add(new SwitchCommand(home.Devices[0], new DeviceProxy(home.Devices[0], owner), false));
            night.Commands.Add(new SwitchCommand(home.Devices[2], new DeviceProxy(home.Devices[2], owner), false));
            night.Commands.Add(new SwitchCommand(home.Devices[3], new DeviceProxy(home.Devices[3], owner), true));
            Scene cool = new Scene("Cool Down", "");
            cool.Commands.Add(new SwitchCommand(home.Devices[1], new DeviceProxy(home.Devices[1], owner), true));
            scenes.Scenes.Add(night);
            scenes.Scenes.Add(cool);

            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            WebApplication app = builder.Build();

            app.MapGet("/", () => Results.Content(Page.Html, "text/html"));
            app.MapGet("/api/state", () => Results.Json(new
            {
                message, temp, time, limit = rule.Limit,
                users = home.Users.Select(u => u.Name),
                rooms = new[] { "House", "Ground Floor", "First Floor", "Living Room", "Kitchen", "Bedroom" },
                devices = home.Devices.Select(d => new { d.Id, d.Name, d.Type, d.Room, on = d.IsOn, watts = d.CurrentWatts }),
                scenes = scenes.Scenes.Select(s => new { s.Name, s.Time }),
                alerts = alerts.Alerts, log = log.Log,
                policies = energy.Policies.Select(p => p.Name), policy = energy.Current.Name,
                totalWatts = energy.TotalWatts(home.Devices), kwh = energy.DailyKwh(home.Devices)
            }));
            app.MapPost("/api/switch", (string user, string id, bool on) => { message = home.Control(home.FindUser(user), id, on); });
            app.MapPost("/api/group", (string user, string room, bool on) => { message = home.GroupAction(home.FindUser(user), room, on); });
            app.MapPost("/api/add", (string type, string name, string room) =>
            {
                Device d = home.Install(type, name, room);
                if (d != null) { d.Observers.Add(alerts); d.Observers.Add(log); }
                message = d == null ? "Room not found" : "Added " + name;
            });
            app.MapPost("/api/scene", (string name) => { message = scenes.Run(name); });
            app.MapPost("/api/undo", () => { message = scenes.UndoLast(); });
            app.MapPost("/api/time", (string value) => { time = value; message = scenes.RunAt(value); });
            app.MapPost("/api/temp", (int value) => { temp = value; message = rule.Check(value, scenes); });
            app.MapPost("/api/policy", (string name) => { message = energy.Apply(name, home.Devices); });

            app.Run("http://localhost:5080");
        }
    }

    public static class Page
    {
        public const string Html = """
<!DOCTYPE html>
<html><head><meta charset="utf-8"><title>Smart Home</title>
<style>
body{font-family:Segoe UI,Arial,sans-serif;background:#f3f5f9;margin:0;color:#223}
header{background:#2d4a8a;color:#fff;padding:16px 28px;display:flex;justify-content:space-between;align-items:center}
main{max-width:980px;margin:20px auto;padding:0 16px;display:grid;grid-template-columns:1fr 1fr;gap:16px}
.card{background:#fff;border-radius:12px;padding:16px;box-shadow:0 1px 4px #0002}
h3{margin:0 0 10px;font-size:16px}
.row{display:flex;justify-content:space-between;align-items:center;padding:6px 0;border-bottom:1px solid #eee}
button,select,input{padding:6px 12px;border-radius:8px;border:1px solid #bbc;background:#fff;font-size:14px}
button{cursor:pointer;background:#2d4a8a;color:#fff;border:0;margin:2px}
.on{background:#2e9e5b}
#msg{grid-column:1/3;background:#fff7d6;border-radius:12px;padding:10px 16px}
.wide{grid-column:1/3}
small{color:#667}
</style></head>
<body>
<header><b>Smart Home</b><span>User: <select id="user"></select></span></header>
<main>
<div id="msg"></div>
<div class="card"><h3>Devices</h3><div id="devices"></div></div>
<div class="card"><h3>Rooms</h3><div id="rooms"></div>
<h3 style="margin-top:14px">Add device</h3>
<select id="type"><option>Light</option><option>AC</option><option>Heater</option></select>
<select id="room"><option>Living Room</option><option>Kitchen</option><option>Bedroom</option></select>
<input id="name" placeholder="name" size="10"><button onclick="add()">Add</button></div>
<div class="card"><h3>Scenes and rules</h3><div id="scenes"></div>
<button onclick="post('/api/undo')">Undo</button><hr>
Time: <select id="time" onchange="post('/api/time?value='+this.value)"><option>08:00</option><option>22:00</option></select>
<br><br>Temperature: <input id="temp" type="number" style="width:60px"><button onclick="post('/api/temp?value='+temp.value)">Set</button>
<small id="limit"></small></div>
<div class="card"><h3>Energy</h3><div id="energy"></div>
<select id="policy" onchange="post('/api/policy?name='+this.value)"></select>
<h3 style="margin-top:14px">Alerts</h3><div id="alerts"></div></div>
<div class="card wide"><h3>Activity</h3><div id="log"></div></div>
</main>
<script>
const u=()=>document.getElementById('user').value;
async function post(url){await fetch(url,{method:'POST'});load();}
const sw=(id,on)=>post('/api/switch?user='+u()+'&id='+id+'&on='+on);
const grp=(r,on)=>post('/api/group?user='+u()+'&room='+encodeURIComponent(r)+'&on='+on);
const scene=n=>post('/api/scene?name='+encodeURIComponent(n));
const add=()=>post('/api/add?type='+document.getElementById('type').value+'&room='+encodeURIComponent(document.getElementById('room').value)+'&name='+encodeURIComponent(document.getElementById('name').value||'New device'));
function fill(id,items,keep){const el=document.getElementById(id);if(keep&&el.options.length)return;el.innerHTML=items.map(i=>'<option>'+i+'</option>').join('');}
async function load(){
const s=await (await fetch('/api/state')).json();
fill('user',s.users,true);
msg.textContent=s.message;
devices.innerHTML=s.devices.map(d=>'<div class="row"><span>'+d.Name+' <small>'+d.Room+' / '+d.watts+'W</small></span><button class="'+(d.on?'on':'')+'" onclick="sw(\''+d.Id+'\','+!d.on+')">'+(d.on?'ON':'OFF')+'</button></div>').join('');
rooms.innerHTML=s.rooms.map(r=>'<div class="row"><span>'+r+'</span><span><button onclick="grp(\''+r+'\',true)">All on</button><button onclick="grp(\''+r+'\',false)">All off</button></span></div>').join('');
scenes.innerHTML=s.scenes.map(c=>'<button onclick="scene(\''+c.Name+'\')">'+c.Name+'</button>'+(c.Time?' <small>at '+c.Time+'</small>':'')).join('<br>');
document.getElementById('temp').value=s.temp;
limit.textContent='  (rule: '+s.limit+'+ runs Cool Down)';
time.value=s.time;
energy.innerHTML='<div class="row"><span>Now</span><b>'+s.totalWatts+' W</b></div><div class="row"><span>Estimated per day</span><b>'+s.kwh.toFixed(1)+' kWh</b></div>';
fill('policy',s.policies);policy.value=s.policy;
alerts.innerHTML=s.alerts.slice(0,3).map(a=>'<div class="row">'+a+'</div>').join('')||'<small>No alerts</small>';
log.innerHTML=s.log.map(l=>'<div class="row">'+l+'</div>').join('')||'<small>No activity yet</small>';
}
load();
</script>
</body></html>
""";
    }
}
