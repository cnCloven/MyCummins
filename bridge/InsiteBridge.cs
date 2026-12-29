using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

class InsiteBridge
{
    static string InsiteDir;
    static string DataPackDir;
    static string WebRoot;
    static Assembly MetadataAssembly;
    static Type ReaderType;
    static object MetadataReader;
    static MethodInfo ExecuteQuery;
    static List<string> FaultTables = new List<string>();
    static Dictionary<string, string> Descriptions = new Dictionary<string, string>();
    static List<DbProbe> Probes = new List<DbProbe>();
    static readonly object Gate = new object();

    class DbProbe
    {
        public string Name;
        public string Path;
        public bool Open;
        public string Error;
        public string Sample;
        public string Via;
        public string FailedCall;
    }

    static List<PluginCall> Plugins = new List<PluginCall>();

    [STAThread]
    static int Main(string[] args)
    {
        int port = 8766;
        InsiteDir = @"D:\odx\Intelect\INSITE";
        DataPackDir = @"D:\odx\Intelect\INSITE_DataPack";
        WebRoot = @"D:\odx\MyCummins";
        if (args.Length > 0) port = int.Parse(args[0]);
        if (args.Length > 1) InsiteDir = args[1];
        if (args.Length > 2) DataPackDir = args[2];
        if (args.Length > 3) WebRoot = args[3];

        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e)
        {
            string file = new AssemblyName(e.Name).Name + ".dll";
            string path = Path.Combine(InsiteDir, file);
            if (!File.Exists(path)) return null;
            return Assembly.LoadFrom(path);
        };

        string dll = Path.Combine(InsiteDir, "Cummins.INSITE.Kernel.MetadataServices.dll");
        MetadataAssembly = Assembly.LoadFrom(dll);
        ReaderType = MetadataAssembly.GetType(
            "Cummins.INSITE.Kernel.MetadataServices.MetadataProviders.DatabaseReader");
        if (ReaderType == null)
        {
            Console.Error.WriteLine("DatabaseReader type missing");
            return 1;
        }
        ExecuteQuery = ReaderType.GetMethod("ExecuteQuery",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        string metadata = Path.Combine(DataPackDir, "Metadata.db");
        try
        {
            MetadataReader = Activator.CreateInstance(ReaderType, new object[] { metadata });
            FaultTables = ListFaultTables();
            Probes.Add(new DbProbe { Name = "Metadata.db", Path = metadata, Open = true, Error = "" });
        }
        catch (Exception ex)
        {
            Probes.Add(new DbProbe { Name = "Metadata.db", Path = metadata, Open = false, Error = Innermost(ex) });
        }

        Probes.Add(ProbeOther("FnPDatabase.db", Path.Combine(DataPackDir, "FnPDatabase.db")));
        List<DbProbeResult> owned = BridgeCalls.OpenOwnedDatabases(InsiteDir, DataPackDir);
        for (int i = 0; i < owned.Count; i++)
        {
            Probes.Add(new DbProbe {
                Name = owned[i].Name,
                Path = owned[i].Path,
                Open = owned[i].Open,
                Error = owned[i].Error,
                Sample = owned[i].Sample,
                Via = owned[i].Via,
                FailedCall = owned[i].FailedCall
            });
        }
        Plugins = BridgeCalls.CallPlugins(InsiteDir);

        LoadDescriptions(Path.Combine(InsiteDir, "FaultsInfo_ZH.xml"));

        var listener = new HttpListener();
        listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
        listener.Start();
        Console.WriteLine("InsiteBridge http://127.0.0.1:" + port + "/index.html");
        Console.WriteLine("dll=" + MetadataAssembly.Location);
        Console.WriteLine("fault tables=" + FaultTables.Count);
        while (true)
        {
            HttpListenerContext ctx = listener.GetContext();
            try { Handle(ctx); }
            catch (Exception ex)
            {
                try { WriteText(ctx, 500, "text/plain; charset=utf-8", Innermost(ex)); }
                catch { }
            }
        }
    }

    static DbProbe ProbeOther(string name, string path)
    {
        var probe = new DbProbe { Name = name, Path = path, Open = false, Error = "" };
        object reader = null;
        try
        {
            reader = Activator.CreateInstance(ReaderType, new object[] { path });
            List<Dictionary<string, string>> rows = RunOn(reader, "SELECT name FROM sqlite_master WHERE type='table' LIMIT 3");
            var names = new List<string>();
            for (int i = 0; i < rows.Count; i++)
            {
                string tableName;
                if (rows[i].TryGetValue("name", out tableName)) names.Add(tableName);
            }
            probe.Open = true;
            probe.Sample = string.Join(",", names.ToArray());
        }
        catch (Exception ex)
        {
            probe.Error = Innermost(ex);
        }
        finally
        {
            CloseReader(reader);
        }
        return probe;
    }

    static void CloseReader(object reader)
    {
        if (reader == null) return;
        MethodInfo close = ReaderType.GetMethod("Close",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (close != null)
        {
            try { close.Invoke(reader, null); } catch { }
        }
        IDisposable d = reader as IDisposable;
        if (d != null)
        {
            try { d.Dispose(); } catch { }
        }
    }

    static string Innermost(Exception ex)
    {
        if (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
        while (ex.InnerException != null && ex.Message == "调用的目标发生了异常。") ex = ex.InnerException;
        return ex.GetType().Name + ": " + ex.Message;
    }

    static List<string> ListFaultTables()
    {
        var names = new List<string>();
        List<Dictionary<string, string>> rows = Run(
            "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE 'FaultInfoGroup_%'");
        for (int i = 0; i < rows.Count; i++)
        {
            string name;
            if (!rows[i].TryGetValue("name", out name)) continue;
            if (IsFaultTable(name)) names.Add(name);
        }
        names.Sort(CompareTable);
        return names;
    }

    static int CompareTable(string a, string b)
    {
        int na = TableNumber(a);
        int nb = TableNumber(b);
        if (na != nb) return na.CompareTo(nb);
        return string.CompareOrdinal(a, b);
    }

    static int TableNumber(string name)
    {
        int n;
        int.TryParse(name.Substring("FaultInfoGroup_".Length), out n);
        return n;
    }

    static bool IsFaultTable(string name)
    {
        if (name == null || !name.StartsWith("FaultInfoGroup_")) return false;
        for (int i = "FaultInfoGroup_".Length; i < name.Length; i++)
        {
            if (name[i] < '0' || name[i] > '9') return false;
        }
        return name.Length > "FaultInfoGroup_".Length;
    }

    static List<Dictionary<string, string>> Run(string sql)
    {
        lock (Gate)
        {
            return RunOn(MetadataReader, sql);
        }
    }

    static List<Dictionary<string, string>> RunOn(object db, string sql)
    {
        var rows = new List<Dictionary<string, string>>();
        if (db == null) return rows;
        object raw = ExecuteQuery.Invoke(db, new object[] { sql });
        IDataReader reader = (IDataReader)raw;
        try
        {
            while (reader.Read())
            {
                var row = new Dictionary<string, string>();
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? "" : Convert.ToString(reader.GetValue(i));
                }
                rows.Add(row);
            }
        }
        finally
        {
            reader.Close();
        }
        return rows;
    }

    static void LoadDescriptions(string path)
    {
        if (!File.Exists(path)) return;
        string text = File.ReadAllText(path, Encoding.UTF8);
        MatchCollection matches = Regex.Matches(text, "<STRING ID=\"(\\d+)\">([^<]*)</STRING>");
        for (int i = 0; i < matches.Count; i++)
        {
            Descriptions[matches[i].Groups[1].Value] = DecodeXml(matches[i].Groups[2].Value);
        }
    }

    static string DecodeXml(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = Regex.Replace(text, "&#x([0-9A-Fa-f]+);", delegate(Match m)
        {
            return char.ConvertFromUtf32(Convert.ToInt32(m.Groups[1].Value, 16));
        });
        text = Regex.Replace(text, "&#([0-9]+);", delegate(Match m)
        {
            return char.ConvertFromUtf32(int.Parse(m.Groups[1].Value));
        });
        return text.Replace("&percnt;", "%").Replace("&lt;", "<").Replace("&gt;", ">")
            .Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
    }

    static void Handle(HttpListenerContext ctx)
    {
        string path = ctx.Request.Url.AbsolutePath;
        if (path == "/api/insite/status")
        {
            WriteText(ctx, 200, "application/json; charset=utf-8", StatusJson());
            return;
        }
        if (path == "/api/insite/fault")
        {
            string codeText = ctx.Request.QueryString["code"];
            int code;
            if (!int.TryParse(codeText, out code) || code < 0 || code > 999999)
            {
                WriteText(ctx, 400, "application/json; charset=utf-8",
                    "{\"error\":\"code must be an integer 0..999999\"}");
                return;
            }
            WriteText(ctx, 200, "application/json; charset=utf-8", FaultJson(code));
            return;
        }
        ServeFile(ctx, path);
    }

    static string StatusJson()
    {
        var sb = new StringBuilder();
        sb.Append("{\"dll\":");
        JsonString(sb, MetadataAssembly.Location);
        sb.Append(",\"insite_dir\":");
        JsonString(sb, InsiteDir);
        sb.Append(",\"copied\":false,\"fault_tables\":").Append(FaultTables.Count);
        sb.Append(",\"descriptions\":").Append(Descriptions.Count);
        sb.Append(",\"databases\":[");
        for (int i = 0; i < Probes.Count; i++)
        {
            if (i > 0) sb.Append(',');
            DbProbe p = Probes[i];
            sb.Append("{\"name\":");
            JsonString(sb, p.Name);
            sb.Append(",\"path\":");
            JsonString(sb, p.Path);
            sb.Append(",\"open\":").Append(p.Open ? "true" : "false");
            sb.Append(",\"error\":");
            JsonString(sb, p.Error ?? "");
            sb.Append(",\"sample\":");
            JsonString(sb, p.Sample ?? "");
            sb.Append(",\"via\":");
            JsonString(sb, p.Via ?? "");
            sb.Append(",\"failed_call\":");
            JsonString(sb, p.FailedCall ?? "");
            sb.Append('}');
        }
        sb.Append("],\"plugins\":[");
        for (int n = 0; n < Plugins.Count; n++)
        {
            if (n > 0) sb.Append(',');
            PluginCall c = Plugins[n];
            sb.Append("{\"dll\":");
            JsonString(sb, c.Dll);
            sb.Append(",\"clsid\":");
            JsonString(sb, c.Clsid);
            sb.Append(",\"DllGetClassObject\":");
            JsonString(sb, c.GetClass);
            sb.Append(",\"CreateInstance\":");
            JsonString(sb, c.Create);
            sb.Append(",\"note\":");
            JsonString(sb, c.Note ?? "");
            sb.Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }

    static string FaultJson(int code)
    {
        var sb = new StringBuilder();
        sb.Append("{\"code\":").Append(code);
        sb.Append(",\"dll\":");
        JsonString(sb, MetadataAssembly.Location);
        sb.Append(",\"rows\":[");
        bool any = false;
        if (MetadataReader != null)
        {
            for (int i = 0; i < FaultTables.Count; i++)
            {
                string table = FaultTables[i];
                string sql = "SELECT * FROM " + table + " WHERE FaultCode = " + code.ToString();
                List<Dictionary<string, string>> found;
                try { found = Run(sql); }
                catch (Exception ex)
                {
                    sb.Append("],\"error\":");
                    JsonString(sb, table + ": " + Innermost(ex));
                    sb.Append('}');
                    return sb.ToString();
                }
                for (int r = 0; r < found.Count; r++)
                {
                    if (any) sb.Append(',');
                    any = true;
                    WriteRow(sb, table, found[r]);
                }
            }
        }
        sb.Append("]}");
        return sb.ToString();
    }

    static void WriteRow(StringBuilder sb, string table, Dictionary<string, string> row)
    {
        sb.Append("{\"table\":");
        JsonString(sb, table);
        foreach (KeyValuePair<string, string> pair in row)
        {
            sb.Append(',');
            JsonString(sb, pair.Key);
            sb.Append(':');
            JsonString(sb, pair.Value);
        }
        string resourceId;
        string text = "";
        if (row.TryGetValue("ResourceID", out resourceId) && Descriptions.ContainsKey(resourceId))
            text = Descriptions[resourceId];
        sb.Append(",\"description\":");
        JsonString(sb, text);
        sb.Append('}');
    }

    static void JsonString(StringBuilder sb, string value)
    {
        sb.Append('"');
        if (value != null)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' || c == '"') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
        }
        sb.Append('"');
    }

    static void ServeFile(HttpListenerContext ctx, string urlPath)
    {
        if (urlPath == "/") urlPath = "/index.html";
        string rel = urlPath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        string full = Path.GetFullPath(Path.Combine(WebRoot, rel));
        string root = Path.GetFullPath(WebRoot);
        if (!root.EndsWith(Path.DirectorySeparatorChar.ToString()))
            root = root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
        {
            WriteText(ctx, 404, "text/plain; charset=utf-8", "not found");
            return;
        }
        byte[] bytes = File.ReadAllBytes(full);
        ctx.Response.StatusCode = 200;
        ctx.Response.ContentType = ContentType(full);
        ctx.Response.ContentLength64 = bytes.Length;
        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        ctx.Response.OutputStream.Close();
    }

    static string ContentType(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".html") return "text/html; charset=utf-8";
        if (ext == ".js") return "text/javascript; charset=utf-8";
        if (ext == ".css") return "text/css; charset=utf-8";
        if (ext == ".json") return "application/json; charset=utf-8";
        if (ext == ".xml" || ext == ".odx-d") return "application/xml; charset=utf-8";
        return "application/octet-stream";
    }

    static void WriteText(HttpListenerContext ctx, int status, string type, string body)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(body ?? "");
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = type;
        ctx.Response.ContentLength64 = bytes.Length;
        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
        ctx.Response.OutputStream.Close();
    }
}
