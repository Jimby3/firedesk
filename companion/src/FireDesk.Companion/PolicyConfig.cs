using System.Runtime.InteropServices;

namespace FireDesk.Companion;

/// Sets the Windows default playback device through the undocumented IPolicyConfig COM interface.
public static class PolicyConfig
{
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    class CPolicyConfigClient { }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        // Only SetDefaultEndpoint is called. The ten methods before it hold its vtable slot.
        [PreserveSig] int Unused1(); [PreserveSig] int Unused2(); [PreserveSig] int Unused3();
        [PreserveSig] int Unused4(); [PreserveSig] int Unused5(); [PreserveSig] int Unused6();
        [PreserveSig] int Unused7(); [PreserveSig] int Unused8(); [PreserveSig] int Unused9();
        [PreserveSig] int Unused10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    /// Makes the device the default for the Console (0) and Multimedia (1) roles. Communications stays as it is.
    /// Returns false when Windows refuses.
    public static bool SetDefault(string id)
    {
        var pc = (IPolicyConfig)new CPolicyConfigClient();
        try { return pc.SetDefaultEndpoint(id, 0) == 0 && pc.SetDefaultEndpoint(id, 1) == 0; }
        finally { Marshal.ReleaseComObject(pc); }
    }
}
