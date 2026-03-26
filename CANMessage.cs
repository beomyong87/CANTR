using System;
using System.Collections.Generic;
using System.Text;

namespace CANTR
{
    public class CanMessage
    {
        public string Timestamp { get; set; }
        public int Channel { get; set; }
        public string Direction { get; set; }
        public string IdHex { get; set; }
        public string MessageName { get; set; }
        public int Dlc { get; set; }
        public string DataString { get; set; }

        public CanMessage(int channel, string direction, uint id, string name, int dlc, byte[] data)
        {
            Timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
            Channel = channel;
            Direction = direction;
            IdHex = $"0x{id:X}";
            MessageName = string.IsNullOrEmpty(name) ? "Unknown" : name;
            Dlc = dlc;
            DataString = BitConverter.ToString(data, 0, dlc).Replace("-", " ");
        }
    }
}