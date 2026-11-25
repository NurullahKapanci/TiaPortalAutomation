using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TiaPortalAutomation.Models
{
    public class PlcDataTypeMemberModel : INotifyPropertyChanged
    {
        private string _statusText = string.Empty;
        private string _plcDeviceName = string.Empty;
        private string _folderPath = string.Empty;
        private string _udtName = string.Empty;
        private string _memberName = string.Empty;
        private string _dataType = "Bool";
        private string _startValue = string.Empty;
        private string _comment = string.Empty;

        public string StatusText
        {
            get { return _statusText; }
            set { SetField(ref _statusText, value); }
        }

        public string PlcDeviceName
        {
            get { return _plcDeviceName; }
            set { SetField(ref _plcDeviceName, value); }
        }

        public string FolderPath
        {
            get { return _folderPath; }
            set { SetField(ref _folderPath, value); }
        }

        public string UdtName
        {
            get { return _udtName; }
            set { SetField(ref _udtName, value); }
        }

        public string MemberName
        {
            get { return _memberName; }
            set { SetField(ref _memberName, value); }
        }

        public string DataType
        {
            get { return _dataType; }
            set { SetField(ref _dataType, string.IsNullOrWhiteSpace(value) ? "Bool" : value); }
        }

        public string StartValue
        {
            get { return _startValue; }
            set { SetField(ref _startValue, value); }
        }

        public string Comment
        {
            get { return _comment; }
            set { SetField(ref _comment, value); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        protected bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}