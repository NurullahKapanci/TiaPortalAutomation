using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TiaPortalAutomation.Models
{
    public class DataBlockFieldModel
    {
        public string StatusText { get; set; } = "Yeni Eklenecek";
        public string BlockName { get; set; } = "DB_Process";
        public string FieldName { get; set; } = string.Empty;
        public string DataType { get; set; } = "Real";
        public string InitialValue { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string PlcDeviceName { get; set; } = string.Empty;
    }
}
