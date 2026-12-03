using System.Collections.Generic;
using System.Linq;

namespace SmartHome
{
    public enum Role { Owner, Member, Guest }

    public class User
    {
        public string Name;
        public Role Role;
        public User(string name, Role role) { Name = name; Role = role; }
    }

    public interface IDeviceObserver
    {
        void OnChanged(Device device, string what);
    }

    public interface IControl
    {
        string Switch(bool on);
    }

    public class Device : IControl
    {
        public string Id, Name, Type, Room;
        public bool IsOn;
        public int Watts;
        public List<IDeviceObserver> Observers = new();

        public int CurrentWatts { get { return IsOn ? Watts : 0; } }

        public virtual string Switch(bool on)
        {
            IsOn = on;
            string text = Name + (on ? " is ON" : " is OFF");
            foreach (IDeviceObserver o in Observers) o.OnChanged(this, text);
            return text;
        }
    }

    public abstract class DeviceCreator
    {
        public abstract Device Create(string id, string name);

        public static DeviceCreator For(string type)
        {
            if (type == "Heater") return new HeaterCreator();
            if (type == "AC") return new AcCreator();
            return new LightCreator();
        }
    }

    public class LightCreator : DeviceCreator
    {
        public override Device Create(string id, string name)
        {
            return new Device { Id = id, Name = name, Type = "Light", Watts = 10 };
        }
    }

    public class AcCreator : DeviceCreator
    {
        public override Device Create(string id, string name)
        {
            return new Device { Id = id, Name = name, Type = "AC", Watts = 1500 };
        }
    }

    public class HeaterCreator : DeviceCreator
    {
        public override Device Create(string id, string name)
        {
            return new HeaterAdapter(new OldHeater()) { Id = id, Name = name, Type = "Heater", Watts = 2000 };
        }
    }

    public class OldHeater
    {
        public int Level;
        public void SetPowerLevel(int level) { Level = level; }
    }

    public class HeaterAdapter : Device
    {
        private OldHeater heater;
        public HeaterAdapter(OldHeater heater) { this.heater = heater; }

        public override string Switch(bool on)
        {
            heater.SetPowerLevel(on ? 3 : 0);
            return base.Switch(on);
        }
    }

    public interface IRoomPart
    {
        string Name { get; }
        List<Device> GetDevices();
        IRoomPart Find(string name);
    }

    public class Room : IRoomPart
    {
        public string Name { get; private set; }
        public List<Device> Devices = new();
        public Room(string name) { Name = name; }

        public List<Device> GetDevices() { return Devices; }
        public IRoomPart Find(string name) { return name == Name ? this : null; }
    }

    public class RoomGroup : IRoomPart
    {
        public string Name { get; private set; }
        public List<IRoomPart> Parts = new();
        public RoomGroup(string name) { Name = name; }

        public List<Device> GetDevices() { return Parts.SelectMany(p => p.GetDevices()).ToList(); }

        public IRoomPart Find(string name)
        {
            if (name == Name) return this;
            foreach (IRoomPart p in Parts)
            {
                IRoomPart found = p.Find(name);
                if (found != null) return found;
            }
            return null;
        }
    }

    public class DeviceProxy : IControl
    {
        private Device real;
        private User user;

        public DeviceProxy(Device real, User user) { this.real = real; this.user = user; }

        public string Switch(bool on)
        {
            if (user.Role == Role.Guest && real.Type != "Light")
                return "Denied: guests can only control lights";
            return real.Switch(on);
        }
    }

    public class Home
    {
        public List<User> Users = new();
        public List<Device> Devices = new();
        public RoomGroup Root = new RoomGroup("House");
        private int next = 1;

        public Home()
        {
            Users.Add(new User("Mina", Role.Owner));
            Users.Add(new User("Sara", Role.Member));
            Users.Add(new User("Guest", Role.Guest));
            RoomGroup ground = new RoomGroup("Ground Floor");
            ground.Parts.Add(new Room("Living Room"));
            ground.Parts.Add(new Room("Kitchen"));
            RoomGroup first = new RoomGroup("First Floor");
            first.Parts.Add(new Room("Bedroom"));
            Root.Parts.Add(ground);
            Root.Parts.Add(first);
            Install("Light", "Living Light", "Living Room");
            Install("AC", "Living AC", "Living Room");
            Install("Light", "Kitchen Light", "Kitchen");
            Install("Light", "Bedroom Light", "Bedroom");
            Install("Heater", "Bedroom Heater", "Bedroom");
        }

        public User FindUser(string name)
        {
            return Users.FirstOrDefault(u => u.Name == name) ?? Users[0];
        }

        public Device Install(string type, string name, string roomName)
        {
            Room room = Root.Find(roomName) as Room;
            if (room == null) return null;
            Device d = DeviceCreator.For(type).Create("d" + next++, name);
            d.Room = roomName;
            room.Devices.Add(d);
            Devices.Add(d);
            return d;
        }

        public string Control(User user, string id, bool on)
        {
            Device d = Devices.FirstOrDefault(x => x.Id == id);
            if (d == null) return "Device not found";
            return new DeviceProxy(d, user).Switch(on);
        }

        public string GroupAction(User user, string partName, bool on)
        {
            IRoomPart part = Root.Find(partName);
            if (part == null) return "Room not found";
            foreach (Device d in part.GetDevices()) new DeviceProxy(d, user).Switch(on);
            return partName + (on ? ": all on" : ": all off");
        }
    }
}
