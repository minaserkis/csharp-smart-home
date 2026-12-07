using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using SmartHome.Core;
using SmartHome.Devices;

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
