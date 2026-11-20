using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiaPortalAutomation.Models
{
    public enum DeviceDiffStatus
    {
        Added,      // Excel'de var, projede yok
        Modified,   // Excel'de var, kayıtlı/mevcut durumuna göre değişmiş
        Unchanged,  // Değişiklik yok
        Removed     // Önceki/mevcut listede vardı, Excel'den çıkarılmış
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
