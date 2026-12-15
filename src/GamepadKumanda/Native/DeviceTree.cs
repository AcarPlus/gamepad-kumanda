using System.Runtime.InteropServices;

namespace GamepadKumanda.Native;

/// <summary>Aygıt ağacından üst aygıtın kimliği (sanal kumandayı gerçeğinden ayırmak için).</summary>
internal static partial class DeviceTree
{
    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int Locate(out uint devInst, string id, uint flags);
    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Parent")]
    private static partial int GetParent(out uint parent, uint devInst, uint flags);
    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_IDW")]
    private static unsafe partial int GetId(uint devInst, char* buffer, int len, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW")]
    private static partial int ListSize(out int len, nint filter, uint flags);
    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW")]
    private static unsafe partial int List(nint filter, char* buffer, int len, uint flags);

    /// <summary>Takılı tüm aygıtların kimlikleri.</summary>
    public static unsafe List<string> PresentIds()
    {
        const uint Present = 0x100; // CM_GETIDLIST_FILTER_PRESENT
        if (ListSize(out int len, 0, Present) != 0 || len <= 0) return [];
        var buf = new char[len];
        fixed (char* b = buf) if (List(0, b, len, Present) != 0) return [];
        return [.. new string(buf).Split('\0', StringSplitOptions.RemoveEmptyEntries)];
    }

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_Status")]
    private static partial int GetStatus(out uint status, out uint problem, uint devInst, uint flags);

    /// <summary>
    /// Aygıtta DN_NEED_RESTART (0x100) var mı: önceki yeniden başlatma açık programlarca reddedilmiş, aygıt çıkar-tak ya da
    /// sistem yeniden başlatılana dek pnputil yeniden başlatmayı kabul etmez.
    /// </summary>
    public static bool NeedsRestart(string instanceId) =>
        Locate(out var dev, instanceId, 0) == 0 && GetStatus(out var st, out _, dev, 0) == 0 && (st & 0x100) != 0;

    /// <summary>Üst aygıtın kimliği; bulunamazsa null.</summary>
    public static unsafe string? Parent(string instanceId)
    {
        if (Locate(out var dev, instanceId, 0) != 0 || GetParent(out var p, dev, 0) != 0) return null;
        char* buf = stackalloc char[400];
        return GetId(p, buf, 400, 0) == 0 ? new string(buf) : null;
    }
}
