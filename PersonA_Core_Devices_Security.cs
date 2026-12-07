using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartHome.Core
{
    public class DeviceEvent
    {
        public DeviceEvent(Device device, string message)
        {
            Time = DateTime.Now;
            Source = device.Name;
            Room = device.Room;
            Message = message;
        }

        public DeviceEvent(string message)
        {
            Time = DateTime.Now;
            Source = "System";
            Room = "all";
            Message = message;
        }

        public DateTime Time { get; private set; }
        public string Source { get; private set; }
        public string Room { get; private set; }
        public string Message { get; private set; }

        public string Text
        {
            get { return string.Format("{0:HH:mm:ss}  {1}  [{2}]  {3}", Time, Source, Room, Message); }
        }
    }

    public interface IDeviceObserver
    {
        void OnDeviceChanged(DeviceEvent deviceEvent);
    }

    public abstract class Device
    {
        protected Device(string id, string name, string room, string kind, string vendor)
        {
            Id = id;
            Name = name;
            Room = room;
            Kind = kind;
            Vendor = vendor;
        }

        public string Id { get; private set; }
        public string Name { get; private set; }
        public string Room { get; private set; }
        public string Kind { get; private set; }
        public string Vendor { get; set; }
        public bool IsOn { get; set; }
        public int Level { get; set; }
        public abstract string Status { get; }

        public virtual void TurnOn()
        {
            IsOn = true;
        }

        public virtual void TurnOff()
        {
            IsOn = false;
        }

        public virtual void SetLevel(int level)
        {
            Level = level;
        }
    }

    public class SmartHomeHub
    {
        private static readonly SmartHomeHub Single = new SmartHomeHub();
        private readonly List<Device> _devices = new List<Device>();
        private readonly List<IDeviceObserver> _observers = new List<IDeviceObserver>();
        private int _counter;

        private SmartHomeHub()
        {
            Role = "Owner";
            Policy = "Comfort";
        }

        public static SmartHomeHub Instance
        {
            get { return Single; }
        }

        public string Role { get; set; }
        public string Policy { get; set; }

        public IReadOnlyList<Device> Devices
        {
            get { return _devices; }
        }

        public string NextId(string prefix)
        {
            _counter++;
            return prefix + "-" + _counter.ToString("00");
        }

        public void Add(Device device)
        {
            _devices.Add(device);
        }

        public Device Find(string id)
        {
            return _devices.FirstOrDefault(d => d.Id == id);
        }

        public void Attach(IDeviceObserver observer)
        {
            if (!_observers.Contains(observer))
            {
                _observers.Add(observer);
            }
        }

        public void Detach(IDeviceObserver observer)
        {
            _observers.Remove(observer);
        }

        public void Notify(DeviceEvent deviceEvent)
        {
            foreach (IDeviceObserver observer in _observers.ToList())
            {
                observer.OnDeviceChanged(deviceEvent);
            }
        }
    }

    public class AccessDeniedException : Exception
    {
        public AccessDeniedException(string message) : base(message)
        {
        }
    }

    public interface IDeviceAccess
    {
        void TurnOn(string deviceId);
        void TurnOff(string deviceId);
        void SetLevel(string deviceId, int level);
    }

    public class DeviceControl : IDeviceAccess
    {
        private readonly SmartHomeHub _hub = SmartHomeHub.Instance;

        public void TurnOn(string deviceId)
        {
            Device device = Required(deviceId);
            device.TurnOn();
            _hub.Notify(new DeviceEvent(device, "turned on, now " + device.Status));
        }

        public void TurnOff(string deviceId)
        {
            Device device = Required(deviceId);
            device.TurnOff();
            _hub.Notify(new DeviceEvent(device, "turned off, now " + device.Status));
        }

        public void SetLevel(string deviceId, int level)
        {
            Device device = Required(deviceId);
            device.SetLevel(level);
            _hub.Notify(new DeviceEvent(device, "level set, now " + device.Status));
        }

        private Device Required(string deviceId)
        {
            Device device = _hub.Find(deviceId);
            if (device == null)
            {
                throw new InvalidOperationException("Unknown device " + deviceId);
            }
            return device;
        }
    }
}

namespace SmartHome.Devices
{
    using SmartHome.Core;

    public class Light : Device
    {
        public Light(string id, string name, string room, string vendor) : base(id, name, room, "Light", vendor)
        {
            Level = 60;
        }

        public override string Status
        {
            get { return (IsOn ? "ON" : "OFF") + ", " + Level + "%"; }
        }

        public override void SetLevel(int level)
        {
            Level = Math.Max(0, Math.Min(100, level));
        }
    }

    public class Thermostat : Device
    {
        public Thermostat(string id, string name, string room, string vendor) : base(id, name, room, "Thermostat", vendor)
        {
            Level = 22;
        }

        public override string Status
        {
            get { return (IsOn ? "ON" : "OFF") + ", " + Level + "C"; }
        }

        public override void SetLevel(int level)
        {
            Level = Math.Max(16, Math.Min(30, level));
        }
    }

    public class Camera : Device
    {
        public Camera(string id, string name, string room, string vendor) : base(id, name, room, "Camera", vendor)
        {
        }

        public override string Status
        {
            get { return IsOn ? "RECORDING" : "OFF"; }
        }
    }

    public class DoorLock : Device
    {
        public DoorLock(string id, string name, string room, string vendor) : base(id, name, room, "Lock", vendor)
        {
            IsOn = true;
        }

        public override string Status
        {
            get { return IsOn ? "LOCKED" : "UNLOCKED"; }
        }
    }

    public abstract class DeviceFactory
    {
        public abstract Device Create(string id, string name, string room);
    }

    public class LightFactory : DeviceFactory
    {
        public override Device Create(string id, string name, string room)
        {
            return new Light(id, name, room, "Standard");
        }
    }

    public class ThermostatFactory : DeviceFactory
    {
        public override Device Create(string id, string name, string room)
        {
            return new Thermostat(id, name, room, "Standard");
        }
    }

    public class CameraFactory : DeviceFactory
    {
        public override Device Create(string id, string name, string room)
        {
            return new Camera(id, name, room, "Standard");
        }
    }

    public class LockFactory : DeviceFactory
    {
        public override Device Create(string id, string name, string room)
        {
            return new DoorLock(id, name, room, "Standard");
        }
    }

    public interface IVendorFactory
    {
        string Vendor { get; }
        Device CreateLight(string id, string name, string room);
        Device CreateThermostat(string id, string name, string room);
        Device CreateCamera(string id, string name, string room);
        Device CreateLock(string id, string name, string room);
    }

    public class AuroraFactory : IVendorFactory
    {
        public string Vendor
        {
            get { return "Aurora"; }
        }

        public Device CreateLight(string id, string name, string room)
        {
            Device device = new LightFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.SetLevel(80);
            device.TurnOn();
            return device;
        }

        public Device CreateThermostat(string id, string name, string room)
        {
            Device device = new ThermostatFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.SetLevel(21);
            device.TurnOn();
            return device;
        }

        public Device CreateCamera(string id, string name, string room)
        {
            Device device = new CameraFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.TurnOn();
            return device;
        }

        public Device CreateLock(string id, string name, string room)
        {
            Device device = new LockFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.TurnOn();
            return device;
        }
    }

    public class NovaFactory : IVendorFactory
    {
        public string Vendor
        {
            get { return "Nova"; }
        }

        public Device CreateLight(string id, string name, string room)
        {
            Device device = new LightFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.SetLevel(45);
            device.TurnOff();
            return device;
        }

        public Device CreateThermostat(string id, string name, string room)
        {
            Device device = new ThermostatFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.SetLevel(24);
            device.TurnOff();
            return device;
        }

        public Device CreateCamera(string id, string name, string room)
        {
            Device device = new CameraFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.TurnOff();
            return device;
        }

        public Device CreateLock(string id, string name, string room)
        {
            Device device = new LockFactory().Create(id, name, room);
            device.Vendor = Vendor;
            device.TurnOn();
            return device;
        }
    }
}

namespace SmartHome.Security
{
    using System.Linq;
    using SmartHome.Core;

    public class DeviceAccessProxy : IDeviceAccess
    {
        private static readonly string[] GuestBlocked = new string[] { "Camera", "Lock" };
        private readonly IDeviceAccess _real;
        private readonly SmartHomeHub _hub = SmartHomeHub.Instance;

        public DeviceAccessProxy(IDeviceAccess real)
        {
            _real = real;
        }

        public void TurnOn(string deviceId)
        {
            Guard(deviceId, "turn it on");
            _real.TurnOn(deviceId);
        }

        public void TurnOff(string deviceId)
        {
            Guard(deviceId, "turn it off");
            _real.TurnOff(deviceId);
        }

        public void SetLevel(string deviceId, int level)
        {
            Guard(deviceId, "change its level");
            _real.SetLevel(deviceId, level);
        }

        private void Guard(string deviceId, string action)
        {
            Device device = _hub.Find(deviceId);
            if (device == null)
            {
                throw new InvalidOperationException("Unknown device " + deviceId);
            }
            if (_hub.Role == "Guest" && GuestBlocked.Contains(device.Kind))
            {
                _hub.Notify(new DeviceEvent(device, "denied, a guest tried to " + action));
                throw new AccessDeniedException("Guest access denied for " + device.Name + " (" + device.Kind + ")");
            }
        }
    }
}
