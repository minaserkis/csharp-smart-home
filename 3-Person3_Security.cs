using System;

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
