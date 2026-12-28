using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace ILink;

// The Bluetooth friendly name is configurable independently of the Windows host name.
internal static class RadioName
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct Info
    {
        public uint Size;
        public ulong Address;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=248)] public string Name;
        public uint DeviceClass;
        public ushort LmpSubversion,Manufacturer;
    }
    [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref uint parameters,out SafeFileHandle radio);
    [DllImport("bthprops.cpl")] static extern bool BluetoothFindNextRadio(IntPtr find,out SafeFileHandle radio);
    [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr find);
    [DllImport("bthprops.cpl")] static extern uint BluetoothGetRadioInfo(SafeFileHandle radio,ref Info info);

    internal static string Read(ulong address)
    {
        uint size=sizeof(uint);
        IntPtr list=BluetoothFindFirstRadio(ref size,out var radio);
        if(list==IntPtr.Zero)return Environment.MachineName;
        try{
            do{
                using var current=radio;
                var info=new Info{Size=(uint)Marshal.SizeOf<Info>(),Name=""};
                if(BluetoothGetRadioInfo(current,ref info)==0 && info.Address==address &&
                   !string.IsNullOrWhiteSpace(info.Name))return info.Name;
            }while(BluetoothFindNextRadio(list,out radio));
        }finally{BluetoothFindRadioClose(list);}
        return Environment.MachineName;
    }
}
