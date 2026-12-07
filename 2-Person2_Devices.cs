using System;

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
