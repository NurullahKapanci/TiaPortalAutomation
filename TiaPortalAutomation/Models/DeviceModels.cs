using System;

namespace TiaPortalAutomation.Models
{
    public enum DeviceDiffStatus
    {
        Added,      // Excel'de var, projede yok
        Modified,   // Excel'de var, kayıtlı/mevcut durumuna göre değişmiş
        Unchanged,  // Değişiklik yok
        Removed     // Önceki/mevcut listede vardı, Excel'den çıkarılmış
    }

    public class DeviceRowModel
    {
        public string DeviceName { get; set; }
        public string OrderNumber { get; set; }
        public string Version { get; set; }
        public string SubnetName { get; set; }
        public string IpAddress { get; set; }

        public bool IsEmptyRow =>
            string.IsNullOrWhiteSpace(DeviceName) &&
            string.IsNullOrWhiteSpace(OrderNumber) &&
            string.IsNullOrWhiteSpace(Version) &&
            string.IsNullOrWhiteSpace(SubnetName) &&
            string.IsNullOrWhiteSpace(IpAddress);

        public string Fingerprint =>
            $"{DeviceName?.Trim()}|{OrderNumber?.Trim()}|{Version?.Trim()}|{SubnetName?.Trim()}|{IpAddress?.Trim()}";

        public DeviceRowModel Clone()
        {
            return new DeviceRowModel
            {
                DeviceName = DeviceName,
                OrderNumber = OrderNumber,
                Version = Version,
                SubnetName = SubnetName,
                IpAddress = IpAddress
            };
        }
    }

    public class DeviceDiffItem
    {
        public DeviceDiffStatus Status { get; set; }
        public DeviceRowModel CurrentRow { get; set; }
        public DeviceRowModel PreviousRow { get; set; }

        public string DeviceName => CurrentRow?.DeviceName ?? PreviousRow?.DeviceName ?? "-";
        public string OrderNumber => CurrentRow?.OrderNumber ?? PreviousRow?.OrderNumber ?? "-";
        public string Version => CurrentRow?.Version ?? PreviousRow?.Version ?? "-";
        public string SubnetName => CurrentRow?.SubnetName ?? PreviousRow?.SubnetName ?? "-";
        public string IpAddress => CurrentRow?.IpAddress ?? PreviousRow?.IpAddress ?? "-";

        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case DeviceDiffStatus.Added: return "Yeni Eklenecek";
                    case DeviceDiffStatus.Modified: return "Güncellenecek";
                    case DeviceDiffStatus.Unchanged: return "Değişiklik Yok";
                    case DeviceDiffStatus.Removed: return "Excel'den Silindi";
                    default: return "-";
                }
            }
        }
    }
}