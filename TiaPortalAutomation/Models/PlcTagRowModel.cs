using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiaPortalAutomation.Models
{
    public class PlcTagRowModel
    {
        public string StatusText { get; set; } = "Yeni Eklenecek";
        public string PlcDeviceName { get; set; } = string.Empty;
        public string TagTableName { get; set; } = "Default tag table";
        public string TagName { get; set; } = string.Empty;
        public string DataType { get; set; } = "Bool";
        public string LogicalAddress { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
    }
}
