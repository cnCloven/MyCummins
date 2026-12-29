using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Odbc;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

class DbProbeResult
{
    public string Name;
    public string Path;
    public bool Open;
    public string Error;
    public string Sample;
    public string Via;
    public string FailedCall;
}

class PluginCall
{
    public string Dll;
    public string Clsid;
    public string GetClass;
    public string Create;
    public string Note;
}

class BridgeCalls
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibrary(string path);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
    static extern IntPtr GetProcAddress(IntPtr module, string name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool SetDllDirectory(string path);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandle(string name);

    [DllImport("kernel32.dll")]
    static extern bool VirtualProtect(IntPtr addr, UIntPtr size, uint prot, out uint old);

    [DllImport("ole32.dll")]
    static extern int CoInitialize(IntPtr reserved);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int DllGetClassObject(ref Guid clsid, ref Guid iid, out IntPtr ppv);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateInstance(IntPtr self, IntPtr outer, ref Guid riid, out IntPtr ppv);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CoCreateFn(ref Guid clsid, IntPtr outer, uint ctx, ref Guid iid, out IntPtr ppv);

    static IntPtr ConManMod;
    static IntPtr CalMod;
    static CoCreateFn RealCreate;
    static CoCreateFn HookCreateDel;
    static readonly Guid IidUnknown = new Guid("00000000-0000-0000-C000-000000000046");
    static readonly Guid IidFactory = new Guid("00000001-0000-0000-C000-000000000046");

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate uint Release(IntPtr self);

    public static List<DbProbeResult> OpenOwnedDatabases(string insite, string dataPack)
    {
        var list = new List<DbProbeResult>();
        list.Add(OpenEcm(insite, dataPack));
        list.Add(OpenEp(insite, dataPack));
        return list;
    }

    static DbProbeResult OpenEcm(string insite, string dataPack)
    {
        string path = Path.Combine(dataPack, "ECMImageAnalyzerData.db");
        var probe = new DbProbeResult();
        probe.Name = "ECMImageAnalyzerData.db";
        probe.Path = path;
        probe.Via = "Cummins.Insite.ECMImageAnalyzer.DatabaseReader.GetDBConnectionInstance";
        probe.FailedCall = MetadataFail(insite, path);
        try
        {
            Assembly asm = Assembly.LoadFrom(Path.Combine(insite, "Cummins.Insite.ECMImageAnalyzer.dll"));
            Type t = asm.GetType("Cummins.Insite.ECMImageAnalyzer.DatabaseReader");
            PropertyInfo prop = t.GetProperty("GetDBConnectionInstance",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            object reader = prop.GetValue(null, null);
            MethodInfo exec = t.GetMethod("ExecuteQuery",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            IDataReader rows = (IDataReader)exec.Invoke(reader, new object[] {
                "SELECT name FROM sqlite_master WHERE type='table' LIMIT 5" });
            var names = new List<string>();
            while (rows.Read()) names.Add(Convert.ToString(rows.GetValue(0)));
            rows.Close();
            MethodInfo close = t.GetMethod("ConnectionClose",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (close != null) close.Invoke(reader, null);
            probe.Open = true;
            probe.Sample = string.Join(",", names.ToArray());
        }
        catch (Exception ex)
        {
            probe.Open = false;
            probe.Error = Innermost(ex);
        }
        return probe;
    }

    static DbProbeResult OpenEp(string insite, string dataPack)
    {
        string path = Path.Combine(dataPack, "EP&EPS.db");
        var probe = new DbProbeResult();
        probe.Name = "EP&EPS.db";
        probe.Path = path;
        probe.Via = "Cummins.Insite.ECMImageAnalyzer.EngineProtectionConstants";
        probe.FailedCall = MetadataFail(insite, path);
        try
        {
            Assembly asm = Assembly.LoadFrom(Path.Combine(insite, "Cummins.Insite.ECMImageAnalyzer.dll"));
            Type constants = asm.GetType("Cummins.Insite.ECMImageAnalyzer.EngineProtectionConstants");
            BindingFlags sf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            string key = (string)constants.GetField("Key", sf).GetValue(null);
            string driver = (string)constants.GetField("DriverString", sf).GetValue(null);
            string fmt = (string)constants.GetField("DBConnectionString", sf).GetValue(null);
            string seeName = (string)constants.GetField("SEEDLLName", sf).GetValue(null);
            string dbName = (string)constants.GetField("EngineProtectionDatabseName", sf).GetValue(null);
            string reg = (string)constants.GetField("RegistrySubKey", sf).GetValue(null);
            string pathValue = (string)constants.GetField("Path", sf).GetValue(null);
            string seeDirKey = (string)constants.GetField("RegistryBasePath", sf).GetValue(null);
            string dllKey = (string)constants.GetField("DLLPathKey", sf).GetValue(null);
            string dir = (string)Registry.LocalMachine.OpenSubKey(reg).GetValue(pathValue);
            string seeDir = (string)Registry.LocalMachine.OpenSubKey(seeDirKey).GetValue(dllKey);
            string cs = driver + string.Format(fmt, dir + dbName, Path.Combine(seeDir, seeName), key);
            OdbcConnection conn = new OdbcConnection(cs);
            conn.Open();
            OdbcCommand cmd = new OdbcCommand("SELECT COUNT(*) FROM EngineProtection", conn);
            object count = cmd.ExecuteScalar();
            cmd.Dispose();
            conn.Close();
            probe.Open = true;
            probe.Sample = "EngineProtection rows=" + count;
        }
        catch (Exception ex)
        {
            probe.Open = false;
            probe.Error = Innermost(ex);
        }
        return probe;
    }

    static string MetadataFail(string insite, string path)
    {
        try
        {
            Assembly asm = Assembly.LoadFrom(Path.Combine(insite, "Cummins.INSITE.Kernel.MetadataServices.dll"));
            Type t = asm.GetType("Cummins.INSITE.Kernel.MetadataServices.MetadataProviders.DatabaseReader");
            Activator.CreateInstance(t, new object[] { path });
            return "";
        }
        catch (Exception ex)
        {
            return "DatabaseReader(\"" + path + "\") -> " + Innermost(ex);
        }
    }

    public static List<PluginCall> CallPlugins(string insite)
    {
        var calls = new List<PluginCall>();
        SetDllDirectory(insite);
        CoInitialize(IntPtr.Zero);
        ConManMod = LoadLibrary(Path.Combine(insite, "ConManAddIn.dll"));
        CalMod = LoadLibrary(Path.Combine(insite, "CalibrationSelection.dll"));
        InstallCoCreateHook(ConManMod);
        InstallCoCreateHook(CalMod);
        string[] dlls = new string[] {
            "AddInFactory.dll", "ConManAddIn.dll", "caldnld.dll", "CalibrationSelection.dll"
        };
        Guid factoryIid = new Guid("00000001-0000-0000-C000-000000000046");
        Guid unknown = new Guid("00000000-0000-0000-C000-000000000046");
        for (int d = 0; d < dlls.Length; d++)
        {
            string path = Path.Combine(insite, dlls[d]);
            IntPtr mod = LoadLibrary(path);
            if (mod == IntPtr.Zero)
            {
                calls.Add(new PluginCall {
                    Dll = dlls[d], Clsid = "", GetClass = "LoadLibrary failed",
                    Create = "", Note = "Win32 " + Marshal.GetLastWin32Error().ToString()
                });
                continue;
            }
            IntPtr proc = GetProcAddress(mod, "DllGetClassObject");
            DllGetClassObject getClass = (DllGetClassObject)Marshal.GetDelegateForFunctionPointer(proc, typeof(DllGetClassObject));
            List<Guid> guids = Guids(path);
            int factories = 0;
            for (int i = 0; i < guids.Count; i++)
            {
                Guid clsid = guids[i];
                IntPtr factory;
                int hr = getClass(ref clsid, ref factoryIid, out factory);
                if (hr != 0) continue;
                factories++;
                var call = new PluginCall();
                call.Dll = dlls[d];
                call.Clsid = clsid.ToString("B");
                call.GetClass = "0x" + hr.ToString("X8");
                string id = clsid.ToString("D");
                bool hold = string.Compare(id, "e167a5da-2fec-4996-b2cf-ece9e62f934f", StringComparison.OrdinalIgnoreCase) == 0
                    || string.Compare(id, "052113ad-8285-4e41-83fa-66b61c7458df", StringComparison.OrdinalIgnoreCase) == 0;
                int chr = Create(factory, unknown, !hold);
                call.Create = "0x" + chr.ToString("X8");
                if (chr == 0 && hold)
                    call.Note = "IClassFactory.CreateInstance returned IUnknown. Reference kept: the last Release in this DLL reads a null interface and ends the process.";
                else if (chr == 0 && string.Compare(id, "23cb752c-531c-48e6-8974-d5a1e851842c", StringComparison.OrdinalIgnoreCase) == 0)
                    call.Note = "IClassFactory.CreateInstance returned IUnknown. CoCreateInstance of {0C20D2FE-7E47-48CE-90D2-933B3950FF75} was served from CalibrationSelection.dll.";
                else if (chr == 0)
                    call.Note = "IClassFactory.CreateInstance returned IUnknown";
                else
                    call.Note = HResultName(chr);
                ReleaseCom(factory);
                calls.Add(call);
            }
            if (factories == 0)
            {
                calls.Add(new PluginCall {
                    Dll = dlls[d], Clsid = "", GetClass = "no class factory",
                    Create = "", Note = "DllGetClassObject exported, no scanned GUID returned S_OK"
                });
            }
        }
        return calls;
    }

    static string HResultName(int hr)
    {
        if (hr == unchecked((int)0x80040110)) return "CLASS_E_NOAGGREGATION";
        if (hr == unchecked((int)0x80040154)) return "REGDB_E_CLASSNOTREG";
        if (hr == unchecked((int)0x80040111)) return "CLASS_E_CLASSNOTAVAILABLE";
        return "";
    }

    static int Create(IntPtr factory, Guid iid, bool releaseObject)
    {
        IntPtr vtbl = Marshal.ReadIntPtr(factory);
        IntPtr fn = Marshal.ReadIntPtr(vtbl, 3 * IntPtr.Size);
        CreateInstance create = (CreateInstance)Marshal.GetDelegateForFunctionPointer(fn, typeof(CreateInstance));
        IntPtr obj;
        int hr = create(factory, IntPtr.Zero, ref iid, out obj);
        if (hr == 0 && obj != IntPtr.Zero && releaseObject) ReleaseCom(obj);
        return hr;
    }

    static void InstallCoCreateHook(IntPtr module)
    {
        if (module == IntPtr.Zero) return;
        if (RealCreate == null)
        {
            IntPtr ole = GetModuleHandle("ole32.dll");
            RealCreate = (CoCreateFn)Marshal.GetDelegateForFunctionPointer(
                GetProcAddress(ole, "CoCreateInstance"), typeof(CoCreateFn));
            HookCreateDel = HookCreate;
        }
        long baseAddr = module.ToInt64();
        int pe = Marshal.ReadInt32(new IntPtr(baseAddr + 0x3C));
        short magic = Marshal.ReadInt16(new IntPtr(baseAddr + pe + 24));
        int dd = magic == 0x20B ? pe + 24 + 112 : pe + 24 + 96;
        int impRva = Marshal.ReadInt32(new IntPtr(baseAddr + dd + 8));
        long desc = baseAddr + impRva;
        while (true)
        {
            int oft = Marshal.ReadInt32(new IntPtr(desc));
            int nameRva = Marshal.ReadInt32(new IntPtr(desc + 12));
            int ft = Marshal.ReadInt32(new IntPtr(desc + 16));
            if (oft == 0 && nameRva == 0) break;
            string dll = Marshal.PtrToStringAnsi(new IntPtr(baseAddr + nameRva));
            if (string.Equals(dll, "ole32.dll", StringComparison.OrdinalIgnoreCase))
            {
                int index = 0;
                while (true)
                {
                    long val = Marshal.ReadInt64(new IntPtr(baseAddr + oft + index * 8));
                    if (val == 0) break;
                    if ((val & unchecked((long)0x8000000000000000)) == 0)
                    {
                        string name = Marshal.PtrToStringAnsi(new IntPtr(baseAddr + (val & 0x7FFFFFFF) + 2));
                        if (name == "CoCreateInstance")
                        {
                            IntPtr slot = new IntPtr(baseAddr + ft + index * 8);
                            uint old;
                            VirtualProtect(slot, new UIntPtr(8), 0x04, out old);
                            Marshal.WriteIntPtr(slot, Marshal.GetFunctionPointerForDelegate(HookCreateDel));
                            uint ignored;
                            VirtualProtect(slot, new UIntPtr(8), old, out ignored);
                        }
                    }
                    index++;
                }
            }
            desc += 20;
        }
    }

    static int HookCreate(ref Guid clsid, IntPtr outer, uint ctx, ref Guid iid, out IntPtr ppv)
    {
        int hr = RealCreate(ref clsid, outer, ctx, ref iid, out ppv);
        if (hr == 0) return hr;
        int alt = InProc(ConManMod, ref clsid, outer, ref iid, out ppv);
        if (alt != 0) alt = InProc(CalMod, ref clsid, outer, ref iid, out ppv);
        return alt == 0 ? 0 : hr;
    }

    static int InProc(IntPtr mod, ref Guid clsid, IntPtr outer, ref Guid iid, out IntPtr ppv)
    {
        ppv = IntPtr.Zero;
        if (mod == IntPtr.Zero) return unchecked((int)0x80040154);
        IntPtr proc = GetProcAddress(mod, "DllGetClassObject");
        if (proc == IntPtr.Zero) return unchecked((int)0x80040154);
        DllGetClassObject get = (DllGetClassObject)Marshal.GetDelegateForFunctionPointer(proc, typeof(DllGetClassObject));
        Guid factoryIid = IidFactory;
        IntPtr factory;
        int hr = get(ref clsid, ref factoryIid, out factory);
        if (hr != 0 || factory == IntPtr.Zero) return hr == 0 ? unchecked((int)0x80040111) : hr;
        int chr = CreateRaw(factory, outer, ref iid, out ppv);
        ReleaseCom(factory);
        return chr;
    }

    static int CreateRaw(IntPtr factory, IntPtr outer, ref Guid iid, out IntPtr obj)
    {
        IntPtr vtbl = Marshal.ReadIntPtr(factory);
        IntPtr fn = Marshal.ReadIntPtr(vtbl, 3 * IntPtr.Size);
        CreateInstance create = (CreateInstance)Marshal.GetDelegateForFunctionPointer(fn, typeof(CreateInstance));
        return create(factory, outer, ref iid, out obj);
    }

    static void ReleaseCom(IntPtr com)
    {
        IntPtr vtbl = Marshal.ReadIntPtr(com);
        IntPtr fn = Marshal.ReadIntPtr(vtbl, 2 * IntPtr.Size);
        Release release = (Release)Marshal.GetDelegateForFunctionPointer(fn, typeof(Release));
        release(com);
    }

    static List<Guid> Guids(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        string ascii = Encoding.GetEncoding(28591).GetString(data);
        var found = new List<Guid>();
        var seen = new Dictionary<string, bool>();
        Collect(ascii, found, seen);
        var sb = new StringBuilder();
        for (int i = 0; i + 1 < data.Length; i += 2)
        {
            int c = data[i] | (data[i + 1] << 8);
            sb.Append(c >= 32 && c < 127 ? (char)c : '\n');
        }
        Collect(sb.ToString(), found, seen);
        return found;
    }

    static void Collect(string text, List<Guid> found, Dictionary<string, bool> seen)
    {
        MatchCollection matches = Regex.Matches(text, "\\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\\}");
        for (int i = 0; i < matches.Count; i++)
        {
            string key = matches[i].Value.ToUpperInvariant();
            if (seen.ContainsKey(key)) continue;
            seen[key] = true;
            Guid g;
            if (Guid.TryParse(matches[i].Value, out g)) found.Add(g);
        }
    }

    static string Innermost(Exception ex)
    {
        if (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
        while (ex.InnerException != null && ex.Message == "调用的目标发生了异常。") ex = ex.InnerException;
        return ex.GetType().Name + ": " + ex.Message;
    }
}
