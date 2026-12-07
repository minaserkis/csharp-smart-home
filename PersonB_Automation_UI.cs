using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using SmartHome.Automation;
using SmartHome.Core;
using SmartHome.Devices;
using SmartHome.Security;

namespace SmartHome.Automation
{
    public interface IEnergyPolicy
    {
        string Name { get; }
        void Apply(IReadOnlyList<Device> devices, IDeviceAccess access);
    }

    public class ComfortPolicy : IEnergyPolicy
    {
        public string Name
        {
            get { return "Comfort"; }
        }

        public void Apply(IReadOnlyList<Device> devices, IDeviceAccess access)
        {
            foreach (Device device in devices)
            {
                if (device is Light)
                {
                    access.TurnOn(device.Id);
                    access.SetLevel(device.Id, 90);
                }
                else if (device is Thermostat)
                {
                    access.TurnOn(device.Id);
                    access.SetLevel(device.Id, 22);
                }
                else if (device is Camera)
                {
                    access.TurnOff(device.Id);
                }
            }
        }
    }

    public class EcoPolicy : IEnergyPolicy
    {
        public string Name
        {
            get { return "Eco"; }
        }

        public void Apply(IReadOnlyList<Device> devices, IDeviceAccess access)
        {
            foreach (Device device in devices)
            {
                if (device is Light)
                {
                    access.TurnOn(device.Id);
                    access.SetLevel(device.Id, 40);
                }
                else if (device is Thermostat)
                {
                    access.TurnOn(device.Id);
                    access.SetLevel(device.Id, 26);
                }
                else if (device is Camera)
                {
                    access.TurnOn(device.Id);
                }
            }
        }
    }

    public class AwayPolicy : IEnergyPolicy
    {
        public string Name
        {
            get { return "Away"; }
        }

        public void Apply(IReadOnlyList<Device> devices, IDeviceAccess access)
        {
            foreach (Device device in devices)
            {
                if (device is Light)
                {
                    access.TurnOff(device.Id);
                }
                else if (device is Thermostat)
                {
                    access.SetLevel(device.Id, 28);
                    access.TurnOff(device.Id);
                }
                else if (device is Camera)
                {
                    access.TurnOn(device.Id);
                }
                else if (device is DoorLock)
                {
                    access.TurnOn(device.Id);
                }
            }
        }
    }

    public class EnergyManager
    {
        private readonly IDeviceAccess _access;
        private readonly SmartHomeHub _hub = SmartHomeHub.Instance;

        public EnergyManager(IDeviceAccess access)
        {
            _access = access;
            Policy = new ComfortPolicy();
        }

        public IEnergyPolicy Policy { get; private set; }

        public void Switch(string name)
        {
            if (name == "Comfort")
            {
                Policy = new ComfortPolicy();
            }
            else if (name == "Eco")
            {
                Policy = new EcoPolicy();
            }
            else if (name == "Away")
            {
                Policy = new AwayPolicy();
            }
            else
            {
                throw new InvalidOperationException("Unknown policy " + name);
            }

            Policy.Apply(_hub.Devices, _access);
            _hub.Policy = Policy.Name;
            _hub.Notify(new DeviceEvent("Energy policy switched to " + Policy.Name));
        }
    }

    public class ActivityLogObserver : IDeviceObserver
    {
        private readonly List<string> _lines = new List<string>();

        public IReadOnlyList<string> Lines
        {
            get { return _lines; }
        }

        public void OnDeviceChanged(DeviceEvent deviceEvent)
        {
            _lines.Add(deviceEvent.Text);
            if (_lines.Count > 300)
            {
                _lines.RemoveAt(0);
            }
        }
    }

    public class DashboardObserver : IDeviceObserver
    {
        private readonly ConcurrentQueue<string> _pending = new ConcurrentQueue<string>();

        public int Received { get; private set; }

        public void OnDeviceChanged(DeviceEvent deviceEvent)
        {
            Received++;
            _pending.Enqueue(deviceEvent.Text);
            while (_pending.Count > 100)
            {
                string ignored;
                _pending.TryDequeue(out ignored);
            }
        }

        public List<string> Drain()
        {
            List<string> lines = new List<string>();
            string line;
            while (_pending.TryDequeue(out line))
            {
                lines.Add(line);
            }
            return lines;
        }
    }

    public class AutomationRule
    {
        public AutomationRule(string name, int threshold, int target, bool lightsOff)
        {
            Name = name;
            Threshold = threshold;
            Target = target;
            LightsOff = lightsOff;
        }

        public string Name { get; private set; }
        public int Threshold { get; private set; }
        public int Target { get; private set; }
        public bool LightsOff { get; private set; }

        public bool Matches(int temperature)
        {
            return temperature >= Threshold;
        }
    }

    public class RuleEngine
    {
        private readonly IDeviceAccess _access;
        private readonly SmartHomeHub _hub = SmartHomeHub.Instance;
        private readonly List<AutomationRule> _rules = new List<AutomationRule>();

        public RuleEngine(IDeviceAccess access)
        {
            _access = access;
            _rules.Add(new AutomationRule("Heat guard", 27, 22, false));
            _rules.Add(new AutomationRule("Night saving", 31, 25, true));
        }

        public IReadOnlyList<AutomationRule> Rules
        {
            get { return _rules; }
        }

        public List<string> Evaluate(int temperature)
        {
            List<string> fired = new List<string>();
            foreach (AutomationRule rule in _rules)
            {
                if (!rule.Matches(temperature))
                {
                    continue;
                }
                foreach (Device device in _hub.Devices.ToList())
                {
                    if (device is Thermostat)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, rule.Target);
                    }
                    else if (rule.LightsOff && device is Light)
                    {
                        _access.TurnOff(device.Id);
                    }
                }
                fired.Add(rule.Name);
                _hub.Notify(new DeviceEvent("Rule " + rule.Name + " fired at " + temperature + "C, thermostat set to " + rule.Target + "C"));
            }
            return fired;
        }
    }
}

namespace SmartHome.App
{
    public class SmartHomeFacade
    {
        private readonly SmartHomeHub _hub = SmartHomeHub.Instance;
        private readonly IDeviceAccess _access;
        private readonly EnergyManager _energy;
        private readonly RuleEngine _rules;
        private readonly ActivityLogObserver _activity;
        private readonly Stack<List<DeviceState>> _undo = new Stack<List<DeviceState>>();

        public SmartHomeFacade()
        {
            _access = new DeviceAccessProxy(new DeviceControl());
            _activity = new ActivityLogObserver();
            Dashboard = new DashboardObserver();
            _hub.Attach(_activity);
            _hub.Attach(Dashboard);
            _energy = new EnergyManager(_access);
            _rules = new RuleEngine(_access);
        }

        public DashboardObserver Dashboard { get; private set; }

        public string SetRole(string role)
        {
            _hub.Role = role == "Guest" ? "Guest" : "Owner";
            _hub.Notify(new DeviceEvent("Access role changed to " + _hub.Role));
            return "Role is now " + _hub.Role;
        }

        public string AddDevice(string kind, string name, string room)
        {
            DeviceFactory factory = FactoryFor(kind);
            Device device = factory.Create(_hub.NextId(kind), name, room);
            _hub.Add(device);
            _hub.Notify(new DeviceEvent(device, "added to " + room));
            return device.Name + " (" + device.Kind + ") added to " + room;
        }

        public string InstallKit(string vendor, string room)
        {
            IVendorFactory factory = vendor == "Nova" ? (IVendorFactory)new NovaFactory() : new AuroraFactory();
            List<Device> kit = new List<Device>();
            kit.Add(factory.CreateLight(_hub.NextId("Light"), "Ceiling Light", room));
            kit.Add(factory.CreateThermostat(_hub.NextId("Thermostat"), "Thermostat", room));
            kit.Add(factory.CreateCamera(_hub.NextId("Camera"), "Camera", room));
            kit.Add(factory.CreateLock(_hub.NextId("Lock"), "Door Lock", room));
            foreach (Device device in kit)
            {
                _hub.Add(device);
            }
            _hub.Notify(new DeviceEvent(factory.Vendor + " kit installed in " + room + ", " + kit.Count + " devices"));
            return factory.Vendor + " kit installed in " + room;
        }

        public string Toggle(string deviceId)
        {
            Device device = _hub.Find(deviceId);
            if (device == null)
            {
                throw new InvalidOperationException("Unknown device " + deviceId);
            }
            if (device.IsOn)
            {
                _access.TurnOff(deviceId);
            }
            else
            {
                _access.TurnOn(deviceId);
            }
            return device.Name + " is now " + device.Status;
        }

        public string GroupAction(string room, string action)
        {
            List<Device> targets = _hub.Devices.Where(d => room == "All" || d.Room == room).ToList();
            List<string> denied = new List<string>();
            foreach (Device device in targets)
            {
                try
                {
                    if (action == "Off")
                    {
                        _access.TurnOff(device.Id);
                    }
                    else if (action == "On")
                    {
                        _access.TurnOn(device.Id);
                    }
                    else if (action == "Dim" && device is Light)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, 25);
                    }
                }
                catch (AccessDeniedException deniedException)
                {
                    denied.Add(deniedException.Message);
                }
            }
            _hub.Notify(new DeviceEvent("Group " + action + " on " + room + ", " + targets.Count + " devices, " + denied.Count + " denied"));
            string message = action + " applied to " + room + ", " + targets.Count + " devices";
            if (denied.Count > 0)
            {
                message = message + ", denied " + denied.Count + " times: " + string.Join("; ", denied);
            }
            return message;
        }

        public string ApplyScene(string name)
        {
            RequireOwner("apply a scene");
            List<DeviceState> snapshot = _hub.Devices.Select(d => new DeviceState(d.Id, d.IsOn, d.Level)).ToList();
            foreach (Device device in _hub.Devices.ToList())
            {
                if (name == "Good Night")
                {
                    if (device is Light)
                    {
                        _access.TurnOff(device.Id);
                    }
                    else if (device is Thermostat)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, 21);
                    }
                    else if (device is Camera)
                    {
                        _access.TurnOn(device.Id);
                    }
                    else if (device is DoorLock)
                    {
                        _access.TurnOn(device.Id);
                    }
                }
                else if (name == "Movie")
                {
                    if (device is Light)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, 20);
                    }
                    else if (device is Thermostat)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, 23);
                    }
                    else if (device is Camera)
                    {
                        _access.TurnOff(device.Id);
                    }
                }
                else if (name == "Morning")
                {
                    if (device is Light)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, 85);
                    }
                    else if (device is Thermostat)
                    {
                        _access.TurnOn(device.Id);
                        _access.SetLevel(device.Id, 24);
                    }
                    else if (device is Camera)
                    {
                        _access.TurnOff(device.Id);
                    }
                    else if (device is DoorLock)
                    {
                        _access.TurnOff(device.Id);
                    }
                }
            }
            _undo.Push(snapshot);
            _hub.Notify(new DeviceEvent("Scene " + name + " applied to " + snapshot.Count + " devices"));
            return "Scene " + name + " applied";
        }

        public string Undo()
        {
            RequireOwner("undo a scene");
            if (_undo.Count == 0)
            {
                throw new InvalidOperationException("Nothing to undo");
            }
            List<DeviceState> snapshot = _undo.Pop();
            foreach (DeviceState state in snapshot)
            {
                Device device = _hub.Find(state.Id);
                if (device == null)
                {
                    continue;
                }
                device.IsOn = state.IsOn;
                device.Level = state.Level;
            }
            _hub.Notify(new DeviceEvent("Scene undone, " + snapshot.Count + " devices restored"));
            return "Last scene undone, " + snapshot.Count + " devices restored";
        }

        public string SwitchPolicy(string name)
        {
            RequireOwner("change the energy policy");
            _energy.Switch(name);
            return "Energy policy is now " + _hub.Policy;
        }

        public string RunAutomation(int temperature)
        {
            RequireOwner("run automation rules");
            List<string> fired = _rules.Evaluate(temperature);
            if (fired.Count == 0)
            {
                return "No rule matched " + temperature + "C";
            }
            return "Rules fired: " + string.Join(", ", fired);
        }

        public object Snapshot()
        {
            return new
            {
                role = _hub.Role,
                policy = _hub.Policy,
                undo = _undo.Count,
                rooms = _hub.Devices.Select(d => d.Room).Distinct().ToList(),
                rules = _rules.Rules.Select(r => r.Name + " from " + r.Threshold + "C").ToList(),
                log = _activity.Lines.ToList(),
                devices = _hub.Devices.Select(d => new
                {
                    id = d.Id,
                    name = d.Name,
                    kind = d.Kind,
                    vendor = d.Vendor,
                    room = d.Room,
                    status = d.Status,
                    on = d.IsOn
                }).ToList()
            };
        }

        private void RequireOwner(string action)
        {
            if (_hub.Role != "Owner")
            {
                throw new AccessDeniedException("Guests cannot " + action);
            }
        }

        private static DeviceFactory FactoryFor(string kind)
        {
            if (kind == "Light")
            {
                return new LightFactory();
            }
            if (kind == "Thermostat")
            {
                return new ThermostatFactory();
            }
            if (kind == "Camera")
            {
                return new CameraFactory();
            }
            if (kind == "Lock")
            {
                return new LockFactory();
            }
            throw new InvalidOperationException("Unknown device kind " + kind);
        }

        private class DeviceState
        {
            public DeviceState(string id, bool isOn, int level)
            {
                Id = id;
                IsOn = isOn;
                Level = level;
            }

            public string Id { get; private set; }
            public bool IsOn { get; private set; }
            public int Level { get; private set; }
        }
    }

    public static class Program
    {
        public static void Main(string[] args)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            builder.WebHost.UseUrls("http://localhost:5080");
            WebApplication app = builder.Build();
            SmartHomeFacade facade = new SmartHomeFacade();
            Seed(facade);

            app.MapGet("/", () => Results.Content(DashboardPage.Html, "text/html"));
            app.MapGet("/api/state", () => Results.Json(facade.Snapshot()));
            app.MapGet("/api/events", (HttpContext context) => Events(context, facade.Dashboard));
            app.MapPost("/api/add", (string kind, string name, string room) => Run(() => facade.AddDevice(kind, name, room)));
            app.MapPost("/api/kit", (string vendor, string room) => Run(() => facade.InstallKit(vendor, room)));
            app.MapPost("/api/toggle", (string id) => Run(() => facade.Toggle(id)));
            app.MapPost("/api/group", (string room, string action) => Run(() => facade.GroupAction(room, action)));
            app.MapPost("/api/scene", (string name) => Run(() => facade.ApplyScene(name)));
            app.MapPost("/api/undo", () => Run(() => facade.Undo()));
            app.MapPost("/api/policy", (string name) => Run(() => facade.SwitchPolicy(name)));
            app.MapPost("/api/role", (string role) => Run(() => facade.SetRole(role)));
            app.MapPost("/api/automation", (int temperature) => Run(() => facade.RunAutomation(temperature)));

            app.Run();
        }

        private static void Seed(SmartHomeFacade facade)
        {
            facade.AddDevice("Light", "Living Light", "Living Room");
            facade.AddDevice("Thermostat", "Living Thermostat", "Living Room");
            facade.InstallKit("Aurora", "Bedroom");
        }

        private static IResult Run(Func<string> action)
        {
            try
            {
                return Results.Json(new { ok = true, message = action() });
            }
            catch (AccessDeniedException denied)
            {
                return Results.Json(new { ok = false, message = denied.Message }, statusCode: 403);
            }
            catch (Exception error)
            {
                return Results.Json(new { ok = false, message = error.Message }, statusCode: 400);
            }
        }

        private static async Task Events(HttpContext context, DashboardObserver dashboard)
        {
            context.Response.ContentType = "text/event-stream";
            context.Response.Headers["Cache-Control"] = "no-cache";
            while (!context.RequestAborted.IsCancellationRequested)
            {
                foreach (string line in dashboard.Drain())
                {
                    await context.Response.WriteAsync("data: " + line + "\n\n");
                }
                await context.Response.Body.FlushAsync();
                await Task.Delay(300);
            }
        }
    }

    public static class DashboardPage
    {
        public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Smart Home Control Center</title>
<link rel="icon" href="data:,">
<style>
:root{--bg:#0b1120;--card:#16213b;--line:#243252;--text:#e6ecff;--muted:#8ea0c6;--accent:#4dd4ac;--warn:#ff7a7a}
*{box-sizing:border-box}
body{margin:0;font-family:system-ui,"Segoe UI",Arial,sans-serif;background:radial-gradient(1100px 560px at 15% -10%,#1b2a4d,#0b1120 62%);color:var(--text);min-height:100vh}
header{display:flex;align-items:center;justify-content:space-between;padding:16px 26px;border-bottom:1px solid var(--line);background:rgba(10,16,32,.65)}
h1{font-size:18px;margin:0;letter-spacing:.4px}
h1 span{color:var(--accent)}
.badges{display:flex;gap:8px}
.badge{font-size:12px;padding:6px 12px;border-radius:999px;border:1px solid var(--line);background:#0e1730;color:var(--muted)}
.badge b{color:var(--text);font-weight:600}
main{display:grid;grid-template-columns:560px 1fr;gap:18px;padding:18px 26px 26px;align-items:start}
.controls{display:grid;grid-template-columns:1fr 1fr;gap:14px;align-items:start}
.stack{display:grid;gap:14px}
.card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:14px 16px}
.card h2{font-size:12px;text-transform:uppercase;letter-spacing:1.2px;color:var(--muted);margin:0 0 10px}
label{font-size:12px;color:var(--muted);display:block;margin:8px 0 4px}
select,input{width:100%;padding:8px 10px;border-radius:9px;border:1px solid var(--line);background:#0e1730;color:var(--text);font-size:13px}
button{margin-top:10px;width:100%;padding:9px 10px;border-radius:9px;border:0;background:var(--accent);color:#062018;font-weight:600;font-size:13px;cursor:pointer}
button.ghost{background:#1b2b4d;color:var(--text);border:1px solid var(--line)}
button.mini{width:auto;margin:0;padding:5px 12px;font-size:12px;background:#1b2b4d;color:var(--text);border:1px solid var(--line)}
.row{display:grid;grid-template-columns:1fr 1fr;gap:8px}
table{width:100%;border-collapse:collapse;font-size:13px}
th{text-align:left;font-size:11px;letter-spacing:1px;text-transform:uppercase;color:var(--muted);padding:8px 10px;border-bottom:1px solid var(--line)}
td{padding:9px 10px;border-bottom:1px solid rgba(36,50,82,.6)}
td.status{color:var(--accent);font-variant-numeric:tabular-nums}
.pill{font-size:11px;padding:3px 9px;border-radius:999px;background:#12203c;border:1px solid var(--line);color:var(--muted)}
.log{height:260px;overflow:auto;font-family:ui-monospace,Consolas,monospace;font-size:12px;line-height:1.7;color:#b9c7e6}
.log div{border-bottom:1px dashed rgba(36,50,82,.5);padding:2px 0}
.toast{position:fixed;right:22px;bottom:22px;background:#0e1730;border:1px solid var(--line);border-left:3px solid var(--accent);padding:10px 14px;border-radius:10px;font-size:13px;max-width:440px;opacity:0;transition:opacity .2s}
.toast.show{opacity:1}
.toast.bad{border-left-color:var(--warn);color:#ffd3d3}
</style>
</head>
<body>
<header>
  <h1>Smart Home <span>Control Center</span></h1>
  <div class="badges">
    <div class="badge">Role <b id="role">Owner</b></div>
    <div class="badge">Policy <b id="policy">Comfort</b></div>
    <div class="badge">Undo stack <b id="undo">0</b></div>
  </div>
</header>
<main>
  <section class="controls">
    <div class="card">
      <h2>Add device</h2>
      <label>Type</label>
      <select id="kind"><option>Light</option><option>Thermostat</option><option>Camera</option><option>Lock</option></select>
      <label>Name</label>
      <input id="devName" value="Kitchen Light">
      <label>Room</label>
      <input id="devRoom" value="Kitchen">
      <button onclick="addDevice()">Add device</button>
    </div>
    <div class="card">
      <h2>Vendor kit</h2>
      <label>Vendor family</label>
      <select id="vendor"><option>Aurora</option><option>Nova</option></select>
      <label>Room</label>
      <input id="kitRoom" value="Study">
      <button onclick="installKit()">Install kit</button>
    </div>
    <div class="card">
      <h2>Group action</h2>
      <div class="row">
        <div><label>Room</label><select id="groupRoom"></select></div>
        <div><label>Action</label><select id="groupAction"><option>On</option><option>Off</option><option>Dim</option></select></div>
      </div>
      <button onclick="groupAction()">Apply to room</button>
    </div>
    <div class="card">
      <h2>Scene</h2>
      <label>Scene</label>
      <select id="scene"><option>Good Night</option><option>Movie</option><option>Morning</option></select>
      <div class="row">
        <div><button onclick="applyScene()">Apply scene</button></div>
        <div><button class="ghost" onclick="undo()">Undo</button></div>
      </div>
    </div>
    <div class="card">
      <h2>Energy policy</h2>
      <label>Policy</label>
      <select id="policySel"><option>Comfort</option><option>Eco</option><option>Away</option></select>
      <button onclick="switchPolicy()">Switch policy</button>
    </div>
    <div class="card">
      <h2>Automation</h2>
      <label>Simulated temperature (C)</label>
      <input id="temp" type="number" value="30">
      <button onclick="runAutomation()">Run rules</button>
    </div>
    <div class="card">
      <h2>Access</h2>
      <label>Current user</label>
      <select id="roleSel"><option>Owner</option><option>Guest</option></select>
      <button onclick="setRole()">Set role</button>
    </div>
  </section>
  <section class="stack">
    <div class="card">
      <h2>Devices</h2>
      <table>
        <thead><tr><th>Name</th><th>Type</th><th>Vendor</th><th>Room</th><th>Status</th><th></th></tr></thead>
        <tbody id="devices"></tbody>
      </table>
    </div>
    <div class="card">
      <h2>Activity log</h2>
      <div class="log" id="log"></div>
    </div>
  </section>
</main>
<div class="toast" id="toast"></div>
<script>
function v(id) { return document.getElementById(id).value; }
function toast(message, bad) {
  var el = document.getElementById('toast');
  el.textContent = message;
  el.className = 'toast show' + (bad ? ' bad' : '');
  clearTimeout(window.timer);
  window.timer = setTimeout(function () { el.className = 'toast'; }, 6000);
}
function call(url) {
  return fetch(url, { method: 'POST' }).then(function (response) {
    return response.json();
  }).then(function (body) {
    toast(body.message, !body.ok);
    return load();
  });
}
function append(line) {
  var log = document.getElementById('log');
  var div = document.createElement('div');
  div.textContent = line;
  log.insertBefore(div, log.firstChild);
}
function load() {
  return fetch('/api/state').then(function (response) {
    return response.json();
  }).then(function (data) {
    document.getElementById('role').textContent = data.role;
    document.getElementById('policy').textContent = data.policy;
    document.getElementById('undo').textContent = data.undo;
    var body = document.getElementById('devices');
    body.innerHTML = '';
    data.devices.forEach(function (d) {
      var row = document.createElement('tr');
      row.innerHTML = '<td>' + d.name + '</td><td><span class="pill">' + d.kind + '</span></td><td>' + d.vendor + '</td><td>' + d.room + '</td><td class="status">' + d.status + '</td>';
      var cell = document.createElement('td');
      var button = document.createElement('button');
      button.className = 'mini';
      button.textContent = 'Switch';
      button.onclick = function () { call('/api/toggle?id=' + encodeURIComponent(d.id)); };
      cell.appendChild(button);
      row.appendChild(cell);
      body.appendChild(row);
    });
    var select = document.getElementById('groupRoom');
    var current = select.value;
    select.innerHTML = '';
    ['All'].concat(data.rooms).forEach(function (room) {
      var option = document.createElement('option');
      option.textContent = room;
      select.appendChild(option);
    });
    if (current) { select.value = current; }
    var log = document.getElementById('log');
    log.innerHTML = '';
    data.log.forEach(append);
  });
}
function addDevice() {
  call('/api/add?kind=' + encodeURIComponent(v('kind')) + '&name=' + encodeURIComponent(v('devName')) + '&room=' + encodeURIComponent(v('devRoom')));
}
function installKit() {
  call('/api/kit?vendor=' + encodeURIComponent(v('vendor')) + '&room=' + encodeURIComponent(v('kitRoom')));
}
function groupAction() {
  call('/api/group?room=' + encodeURIComponent(v('groupRoom')) + '&action=' + encodeURIComponent(v('groupAction')));
}
function applyScene() {
  call('/api/scene?name=' + encodeURIComponent(v('scene')));
}
function undo() {
  call('/api/undo');
}
function switchPolicy() {
  call('/api/policy?name=' + encodeURIComponent(v('policySel')));
}
function runAutomation() {
  call('/api/automation?temperature=' + encodeURIComponent(v('temp')));
}
function setRole() {
  call('/api/role?role=' + encodeURIComponent(v('roleSel')));
}
load();
var events = new EventSource('/api/events');
events.onmessage = function () { load(); };
</script>
</body>
</html>
""";
    }
}
