using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

class SetExeIcon
{
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr LoadLibraryEx(string lpFileName, IntPtr hFile, uint dwFlags);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool FreeLibrary(IntPtr hModule);
    delegate bool EnumResNameProc(IntPtr hModule, IntPtr lpszType, IntPtr lpszName, IntPtr lParam);
    delegate bool EnumResLangProc(IntPtr hModule, IntPtr lpszType, IntPtr lpszName, ushort wIDLanguage, IntPtr lParam);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EnumResourceNames(IntPtr hModule, IntPtr lpszType, EnumResNameProc lpEnumFunc, IntPtr lParam);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EnumResourceLanguages(IntPtr hModule, IntPtr lpszType, IntPtr lpszName, EnumResLangProc lpEnumFunc, IntPtr lParam);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr BeginUpdateResource(string pFileName, bool bDeleteExistingResources);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool UpdateResource(IntPtr hUpdate, IntPtr lpType, IntPtr lpName, ushort wLanguage, byte[] lpData, uint cbData);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool EndUpdateResource(IntPtr hUpdate, bool fDiscard);

    const uint LOAD_LIBRARY_AS_DATAFILE = 0x00000002;
    const int RT_ICON = 3;
    const int RT_GROUP_ICON = 14;

    static int Main(string[] args)
    {
        if (args.Length != 2) { Console.Error.WriteLine("usage: set_exe_icon <exe> <ico>"); return 1; }
        string exe = args[0], ico = args[1];
        byte[] data = File.ReadAllBytes(ico);
        if (data.Length < 6 || BitConverter.ToUInt16(data, 0) != 0 || BitConverter.ToUInt16(data, 2) != 1)
        { Console.Error.WriteLine("Invalid ICO"); return 2; }

        // Enumerate existing icon resources to remove cleanly
        var toDelete = new List<Tuple<IntPtr, IntPtr, ushort>>();
        ushort targetLang = 1033;
        IntPtr mod = LoadLibraryEx(exe, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE);
        if (mod != IntPtr.Zero)
        {
            foreach (int rt in new[] { RT_ICON, RT_GROUP_ICON })
            {
                int curRt = rt;
                EnumResourceNames(mod, (IntPtr)curRt, (hM, lT, lN, lP) =>
                {
                    EnumResourceLanguages(hM, lT, lN, (hM2, lT2, lN2, lang, lP2) =>
                    {
                        toDelete.Add(Tuple.Create((IntPtr)curRt, lN2, lang));
                        if (curRt == RT_GROUP_ICON) targetLang = lang;
                        return true;
                    }, IntPtr.Zero);
                    return true;
                }, IntPtr.Zero);
            }
            FreeLibrary(mod);
        }
        Console.WriteLine("  found " + toDelete.Count + " old icon res, targetLang=" + targetLang);

        ushort count = BitConverter.ToUInt16(data, 4);
        IntPtr h = BeginUpdateResource(exe, false);
        if (h == IntPtr.Zero) { Console.Error.WriteLine("BeginUpdateResource failed: " + Marshal.GetLastWin32Error()); return 3; }

        foreach (var d in toDelete)
            UpdateResource(h, d.Item1, d.Item2, d.Item3, null, 0);

        byte[] grp = new byte[6 + count * 14];
        Array.Copy(data, 0, grp, 0, 6);
        for (int i = 0; i < count; i++)
        {
            int srcOff = 6 + i * 16;
            int dstOff = 6 + i * 14;
            Array.Copy(data, srcOff, grp, dstOff, 12);
            ushort iconId = (ushort)(i + 1);
            grp[dstOff + 12] = (byte)(iconId & 0xFF);
            grp[dstOff + 13] = (byte)((iconId >> 8) & 0xFF);
            uint imgSize = BitConverter.ToUInt32(data, srcOff + 8);
            uint imgOff = BitConverter.ToUInt32(data, srcOff + 12);
            byte[] img = new byte[imgSize];
            Array.Copy(data, imgOff, img, 0, imgSize);
            if (!UpdateResource(h, (IntPtr)RT_ICON, (IntPtr)iconId, targetLang, img, imgSize))
            {
                Console.Error.WriteLine("UpdateResource RT_ICON id=" + iconId + " lang=" + targetLang + " failed: " + Marshal.GetLastWin32Error());
                EndUpdateResource(h, true);
                return 4;
            }
        }
        if (!UpdateResource(h, (IntPtr)RT_GROUP_ICON, (IntPtr)1, targetLang, grp, (uint)grp.Length))
        {
            Console.Error.WriteLine("UpdateResource RT_GROUP_ICON failed: " + Marshal.GetLastWin32Error());
            EndUpdateResource(h, true);
            return 5;
        }
        if (!EndUpdateResource(h, false)) { Console.Error.WriteLine("EndUpdateResource failed: " + Marshal.GetLastWin32Error()); return 6; }
        Console.WriteLine("  OK " + Path.GetFileName(exe) + " <- " + count + " icon(s) from " + Path.GetFileName(ico));
        return 0;
    }
}
