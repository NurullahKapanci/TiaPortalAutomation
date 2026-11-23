namespace TiaPortalAutomation.Models
{
    public class DeviceRowModel
    {
        public string DeviceName { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string SubnetName { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string SubnetMask { get; set; } = "255.255.255.0";
        public string Comment { get; set; } = string.Empty;

        public bool IsEmptyRow =>
            string.IsNullOrWhiteSpace(DeviceName) &&
            string.IsNullOrWhiteSpace(OrderNumber) &&
            string.IsNullOrWhiteSpace(Version) &&
            string.IsNullOrWhiteSpace(SubnetName) &&
            string.IsNullOrWhiteSpace(IpAddress) &&
            string.IsNullOrWhiteSpace(Comment);

        public string HardwareKey =>
            $"{OrderNumber?.Trim()}|{(Version ?? string.Empty).Trim()}".ToUpperInvariant();

        public string ConfigKey =>
            $"{(SubnetName ?? string.Empty).Trim()}|{(IpAddress ?? string.Empty).Trim()}|{(SubnetMask ?? "255.255.255.0").Trim()}|{(Comment ?? string.Empty).Trim()}";

        public string Fingerprint => $"{HardwareKey}||{ConfigKey}";

        public DeviceRowModel Clone()
        {
            return new DeviceRowModel
            {
                DeviceName = DeviceName,
                OrderNumber = OrderNumber,
                Version = Version,
                SubnetName = SubnetName,
                IpAddress = IpAddress,
                SubnetMask = string.IsNullOrWhiteSpace(SubnetMask) ? "255.255.255.0" : SubnetMask,
                Comment = Comment
            };
        }
    }
}