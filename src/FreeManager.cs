using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Globalization;

public class Team
{
    public uint Code; public string Search; public int LeagueId, Fixtures;
    public string Name, Group;
    public uint Id
    {
        get
        {
            return Code >> 14;
        }
    }
    public override string ToString()
    {
        return Name + "   ·   " + Group + "   ·   " + Id;
    }
}
public class Career
{
    public string FileName, Stamp, Warning;
    public Team Current;
    public DateTime Day;
    public List<Team> Teams;
    public Dictionary<string, string> Hashes = new Dictionary<string, string>();
}
public class Engine
{
    // Referências do clube ativo no layout validado para o GOGOSZ Ultimate 2027.
    static int[] offsets = { 39318276, 39505676, 39933352, 41313004 };
    static string[] parts = { "", ".GOGOSZ", ".GOGOSZ_SALA", ".GOGOSZ_ULTIMATE" };
    public static string root = AppDomain.CurrentDomain.BaseDirectory;

    static string cli = Path.Combine(root, "motor", "pes21-ml.exe");
    static Dictionary<uint, string> map = new Dictionary<uint, string>();
    static Engine()
    {
        using (var sr = new StreamReader(typeof(Engine).Assembly.GetManifestResourceStream("clubes.txt")))
        {
            string line;
            while ((line = sr.ReadLine()) != null)
            {
                var v = line.Split(';');
                map[uint.Parse(v[0])] = v[1];
            }
        }
    }
    static void Check(bool ok, string msg)
    {
        if (!ok)
            throw new InvalidDataException(msg);
    }
    static byte[] Digest(byte[] b, int len)
    {
        using (var h = SHA256.Create())
            return h.ComputeHash(b, 0, len);
    }
    public static string Hash(string path)
    {
        using (var h = SHA256.Create())
        using (var s = File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "");
    }
    public static string Slot(int n)
    {
        return "ML" + (n - 1).ToString("X8");
    }
    public static bool Free(string dir, int n)
    {
        return !Directory.EnumerateFileSystemEntries(dir, Slot(n) + "*").Any();
    }
    public static int Number(string file)
    {
        return Convert.ToInt32(Path.GetFileName(file).Substring(2), 16) + 1;
    }
    static void Run(string cmd, string a, string b)
    {
        Check(Hash(cli) == "DCDDE981B8E29C35B87F8A4CBCFB1D5F707502CA58498A13E009C66932CD6490", "Motor incompatível. Extraia o pacote completo novamente.");
        var pi = new ProcessStartInfo(cli, cmd + " \"" + a + "\" \"" + b + "\"");
        pi.UseShellExecute = false;
        pi.CreateNoWindow = true;
        pi.RedirectStandardError = true;
        pi.RedirectStandardOutput = true;
        using (var p = Process.Start(pi))
        {
            var err = p.StandardError.ReadToEndAsync();
            var output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(60000))
            {
                p.Kill();
                throw new Exception("O editor excedeu o tempo de espera.");
            }
            Check(p.ExitCode == 0, "O editor não conseguiu processar o save. " + err.Result);
        }
    }
    static string Temp()
    {
        var path = Path.Combine(Path.GetTempPath(), "FreeManager-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
    static void Clean(string path)
    {
        try
        {
            foreach (string sub in new[] { "dados", "verificar", "saida", "origem", "" })
            {
                var dir = Path.Combine(path, sub);
                if (!Directory.Exists(dir))
                    continue;
                foreach (string f in Directory.GetFiles(dir))
                    File.Delete(f);
                Directory.Delete(dir, false);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    static Career Decode(string path, byte[] b)
    {
        Check(b.Length > 41313012, "Layout incompatível com GOGOSZ 2027.");
        var c = new Career { FileName = path, Teams = new List<Team>() };
        uint code = BitConverter.ToUInt32(b, offsets[0]);
        Check(offsets.All(p => BitConverter.ToUInt32(b, p) == code), "As quatro referências de clube divergem. Use uma carreira com clube ativo.");
        c.Day = new DateTime(BitConverter.ToUInt16(b, 39318268), b[39318270], b[39318271]);
        for (int i = 0; i < 1680; i++)
        {
            int p = 80 + i * 1680;
            uint value = BitConverter.ToUInt32(b, p);
            string group;
            if ((value & 16383) != i || !map.TryGetValue(value >> 14, out group))
                continue;
            string name = Encoding.UTF8.GetString(b, p + 4, 70).Split('\0')[0].Trim();
            if (name.Length == 0 || name.Any(char.IsControl) || name.Contains("\uFFFD"))
                continue;
            var team = new Team { Code = value, Name = name, Group = group };
            if (value == code)
                c.Current = team;
            else
                c.Teams.Add(team);
        }
        Check(c.Current != null && c.Teams.Count > 1000, "Tabela de clubes incompatível. Use o GOGOSZ Ultimate 2027.");
        c.Teams = c.Teams.OrderBy(t => t.Name).ToList();
        return c;
    }
    static byte[] CheckExtras(string file, string ext, string hash)
    {
        byte[] b = File.ReadAllBytes(file + ext);
        string signature = ext == parts[1] ? "GZCOR10" : ext == parts[2] ? "GZSALA01" : "GZMOTOR1";
        Check(b.Length >= 80 && Encoding.ASCII.GetString(b, 0, signature.Length) == signature, "Formato desconhecido em " + ext);
        Check(BitConverter.ToString(b, 8, 32).Replace("-", "") == hash, "Arquivo " + ext + " desatualizado. Salve a carreira pelo jogo em um espaço livre de 1 a 10 ou escolha outra origem.");
        if (ext != parts[1])
            Check(Digest(b, b.Length - 32).SequenceEqual(b.Skip(b.Length - 32)), "Integridade inválida em " + ext);
        return b;
    }
    static Dictionary<string, string> Snapshot(string path)
    {
        return parts.Where(x => File.Exists(path + x)).ToDictionary(x => x, x => Hash(path + x));
    }
    static void Same(Career c, string path)
    {
        var h = Snapshot(path);
        Check(h.Count == c.Hashes.Count && h.All(v => c.Hashes.ContainsKey(v.Key) && c.Hashes[v.Key] == v.Value), "O save mudou. Reabra a carreira no aplicativo.");
    }
    public static Career Open(string file)
    {
        file = Path.GetFullPath(file);
        Check(Regex.IsMatch(Path.GetFileName(file), "^ML[0-9A-Fa-f]{8}$"), "Escolha o arquivo ML sem extensão.");
        var tmp = Temp();
        try
        {
            var hashes = Snapshot(file);
            var dados = Path.Combine(tmp, "dados");
            Run("decrypt", file, dados);
            var raw = File.ReadAllBytes(Path.Combine(dados, "data.dat"));
            var c = Decode(file, raw);
            Prepare(c, raw);
            c.Hashes = hashes;
            Same(c, file);
            try
            {
                Check(hashes.ContainsKey(parts[1]) && hashes.ContainsKey(parts[3]), "Faltam arquivos GOGOSZ. Escolha um save com .GOGOSZ e .GOGOSZ_ULTIMATE.");
                foreach (string ext in hashes.Keys.Where(x => x != ""))
                    CheckExtras(file, ext, hashes[""]);
            }
            catch (InvalidDataException e) { c.Warning = e.Message; }
            return c;
        }
        finally { Clean(tmp); }
    }
    const int Calendar = 39318276, LeagueField = 39512120, MatchBase = 11270100, Stride = 596;
    static int U16(byte[] b, int p)
    {
        return BitConverter.ToUInt16(b, p);
    }
    static uint U32(byte[] b, int p)
    {
        return BitConverter.ToUInt32(b, p);
    }
    static void W16(byte[] b, int p, int v)
    {
        Buffer.BlockCopy(BitConverter.GetBytes((ushort)v), 0, b, p, 2);
    }
    static void W32(byte[] b, int p, uint v)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, p, 4);
    }
    static int DayNumber(int m, int d)
    {
        int[] from = { 0, 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 };
        Check(m >= 1 && m <= 12 && d >= 1 && d <= DateTime.DaysInMonth(2027, m), "Data de partida inválida.");
        return from[m] + d;
    }
    static List<int> Matches(byte[] b, uint code)
    {
        var rows = new List<int>();
        for (int i = 0; i < 30000; i++)
        {
            int x = MatchBase + i * Stride;
            if (U32(b, x - 20) != i || (U32(b, x) != code && U32(b, x + 4) != code))
                continue;
            if (U16(b, x - 12) < 2000 || U16(b, x - 12) > 2200 || U16(b, x - 16) == 65535)
                continue;
            rows.Add(x);
        }
        return rows;
    }
    static int GetLeague(byte[] b, List<int> games)
    {
        var choices = games.Where(x => b[x - 14] < 46).GroupBy(x => U16(b, x - 16)).Where(g => (g.Count() >= 14 || (g.Key == 174 && g.Count() == 10)) && g.Select(x => b[x - 14]).Distinct().Count() == g.Count() && g.Min(x => b[x - 14]) == 0 && g.Max(x => b[x - 14]) + 1 == g.Count()).OrderByDescending(g => g.Count()).ToList();
        Check(choices.Count > 0 && (choices.Count == 1 || choices[0].Count() > choices[1].Count()), "Liga não identificada com segurança para esse clube nesta temporada. Nenhum destino foi gravado.");
        return choices[0].Key;
    }
    static void Events(byte[] b, Team old, Team t, DateTime day, List<int> games, int league)
    {
        // Only edit recognized match entries for the current month, keeping non-match events intact.
        for (int first = 40494220 - 33 * 32; first <= 40494220 + 15 * 32; first += 16 * 32)
        {
            var slots = new List<int>();
            var entries = new List<byte[]>();
            var taken = new HashSet<int>();
            for (int i = 0; i < 16; i++)
            {
                int p = first + 32 * i;
                if (U16(b, p - 4) != day.Year || b[p - 2] != day.Month)
                    continue;
                int id = U16(b, p);
                if (id == 65535)
                {
                    slots.Add(p);
                    entries.Add(new byte[32]);
                    Buffer.BlockCopy(b, p - 8, entries.Last(), 0, 32);
                    continue;
                }
                if (id >= 30000 || !(U32(b, p - 8) == 1 || U32(b, p - 8) == 4))
                    continue;
                int x = MatchBase + Stride * id;
                if (U32(b, x - 20) != id || U32(b, x - 12) != U32(b, p - 4) || (U32(b, x) != old.Code && U32(b, x + 4) != old.Code))
                    continue;
                slots.Add(p);
                bool main = U32(b, p - 8) == 1;
                int y = games.Where(g => !taken.Contains(g) && U16(b, g - 12) == day.Year && b[g - 10] == day.Month && (U16(b, g - 16) == league) == main)
                .OrderBy(g => Math.Abs(b[g - 9] - b[x - 9])).FirstOrDefault();
                if (y == 0)
                    continue;
                taken.Add(y);
                var row = new byte[32];
                W32(row, 0, main ? 1u : 4u);
                W32(row, 4, U32(b, y - 12));
                W32(row, 8, U32(b, y - 20));
                W32(row, 12, (uint)U16(b, y - 16));
                W32(row, 16, b[y - 14]);
                W32(row, 20, (uint)((b[y - 13] >> 4) & 3));
                W32(row, 24, U32(b, y) == t.Code ? U32(b, y + 4) : U32(b, y));
                entries.Add(row);
            }
            if (slots.Count == 0 || taken.Count == 0)
                continue;
            entries = entries.OrderBy(v => v[7]).ToList();
            var empty = new byte[32];
            W32(empty, 4, 65535);
            W32(empty, 8, 65535);
            W32(empty, 12, 65535);
            W32(empty, 16, 55);
            W32(empty, 20, 3);
            W32(empty, 24, uint.MaxValue);
            for (int i = 0; i < slots.Count; i++)
                Buffer.BlockCopy(i < entries.Count ? entries[i] : empty, 0, b, slots[i] - 8, 32);
        }
    }

    static void CalendarFix(byte[] b, Team origin, Team team, DateTime day)
    {
        int today = DayNumber(day.Month, day.Day);
        Check(U16(b, Calendar - 16) == today - 1 && U16(b, Calendar - 12) == 365, "Calendário de formato diferente.");
        int league = U16(b, LeagueField);
        Check(league == GetLeague(b, Matches(b, origin.Code)), "O clube de origem não corresponde à tabela. Use o save anterior à troca.");
        var games = Matches(b, team.Code);
        int nextLeague = GetLeague(b, games);
        var assigned = new Dictionary<int, int>();
        foreach (int x in games)
        {
            int nr = DayNumber(b[x - 10], b[x - 9]);
            bool done = (b[x - 13] & 64) != 0;
            if (assigned.ContainsKey(nr))
            {
                int old = assigned[nr];
                bool wasDone = (b[old - 13] & 64) != 0;
                Check((done && wasDone && nr < today) || done != wasDone, "Há duas partidas no mesmo dia. Troca cancelada para evitar perda de jogos.");
                if (done)
                    continue;
            }
            assigned[nr] = x;
        }
        Check(assigned.Count >= (nextLeague == 174 ? 10 : 14), "Agenda insuficiente.");
        for (int i = 1; i <= 365; i++)
        {
            int q = Calendar + 16 * i;
            Check(U32(b, q) == origin.Code || U32(b, q) == uint.MaxValue, "A agenda contém outro time. Use a carreira original, anterior à troca.");
            int x;
            if (!assigned.TryGetValue(i, out x))
            {
                W32(b, q - 12, uint.MaxValue);
                W32(b, q - 8, 55);
                W32(b, q - 4, 3);
                W32(b, q, uint.MaxValue);
                continue;
            }
            int game = (x - MatchBase) / Stride;
            if (i >= today && (b[x - 13] & 64) == 0)
            {
                int start = Calendar - 16 - (366 - i) * 1732;
                bool ok = false;
                for (int pos = start; pos < start + 1732; pos += 2)
                    if (U16(b, pos) == game)
                    {
                        ok = true;
                        break;
                    }
                Check(ok, "A agenda mundial não confirma a data de uma partida. Troca cancelada.");
            }
            W16(b, q - 12, game);
            W16(b, q - 10, U16(b, x - 16));
            W32(b, q - 8, b[x - 14]);
            W32(b, q - 4, (uint)((b[x - 13] >> 4) & 3));
            W32(b, q, team.Code);
        }
        Events(b, origin, team, day, games, nextLeague);
        W16(b, LeagueField, nextLeague);
        Check(assigned.Values.Count(x => U16(b, x - 16) == nextLeague) == games.Count(x => U16(b, x - 16) == nextLeague), "Partida de liga ausente.");
    }

    static void ValidateAgenda(byte[] b, Team t, int league)
    {
        int leagueGames = 0;
        for (int i = 1; i <= 365; i++)
        {
            int q = Calendar + 16 * i;
            int id = U16(b, q - 12);
            if (id == 65535)
            {
                Check(U32(b, q) == uint.MaxValue, "Dia vazio com clube inesperado.");
                continue;
            }
            int x = MatchBase + Stride * id;
            Check(id < 30000 && U32(b, x - 20) == id && U32(b, q) == t.Code && (U32(b, x) == t.Code || U32(b, x + 4) == t.Code) && U16(b, q - 10) == U16(b, x - 16) && DayNumber(b[x - 10], b[x - 9]) == i, "A partida não corresponde ao clube e à data.");
            if (U16(b, q - 10) == league)
                leagueGames++;
        }
        Check(U16(b, LeagueField) == league && leagueGames >= (league == 174 ? 10 : 14), "Tabela incompatível com a agenda.");
    }
    static void Prepare(Career c, byte[] b)
    {
        var groups = new Dictionary<uint, List<int>>();
        for (int i = 0; i < 30000; i++)
        {
            int x = MatchBase + Stride * i;
            if (U32(b, x - 20) != i || U16(b, x - 12) < 2000 || U16(b, x - 12) > 2200 || U16(b, x - 16) == 65535)
                continue;
            for (int k = 0; k <= 4; k += 4)
            {
                uint code = U32(b, x + k);
                if (code == uint.MaxValue)
                    continue;
                List<int> g;
                if (!groups.TryGetValue(code, out g))
                {
                    g = new List<int>();
                    groups[code] = g;
                }
                g.Add(x);
            }
        }
        foreach (var t in c.Teams)
        {
            List<int> g;
            if (!groups.TryGetValue(t.Code, out g))
                continue;
            try
            {
                t.LeagueId = GetLeague(b, g);
            }
            catch (InvalidDataException) { continue; }
            t.Fixtures = g.Count(x => (b[x - 13] & 64) == 0);
        }
        c.Teams.RemoveAll(t => t.LeagueId == 0);
        var ct = 0;
        for (int i = 1; i <= 365; i++)
        {
            uint code = U32(b, Calendar + 16 * i);
            if (code != uint.MaxValue && code != c.Current.Code)
                ct++;
        }
        if (!Human(b, Row(c.Current.Code)))
            c.Warning = "Use o save original de antes da troca. O indicador de controle diverge do clube.";
        else if (ct > 0)
            c.Warning = "Agenda de outro clube detectada. Selecione o save original de antes da troca.";
    }

    static int Row(uint code)
    {
        return 80 + 1680 * (int)(code & 16383);
    }
    static bool Human(byte[] b, int p)
    {
        return b[p + 1053] == 0;
    }
    static void Move(byte[] b, Team old, Team t)
    {
        int x = Row(old.Code), y = Row(t.Code);
        Check(x != y && U32(b, x) == old.Code && U32(b, y) == t.Code && Human(b, x) && b[y + 1053] == 255, "Controle de clube incompatível. Confira o save de origem.");
        b[x + 1053] = 255;
        b[y + 1053] = 0;
    }
    static string League(Team t)
    {
        if (t.Id == 108 || t.Id == 109)
            return "LaLiga";
        if (t.Group.EndsWith("PREMIER LEAGUE"))
            return "Premier League";
        if (t.Group == "Brasil / SERIE A")
            return "Brasileirão Série A";
        return t.Group;
    }
    public static string Make(Career c, Team t, int n, string dir)
    {
        Check(c.Warning == null, c.Warning);
        Check(n >= 1 && n <= 20 && Free(dir, n), "Destino ocupado ou inválido. Escolha outro slot.");
        Check(c.Teams.Any(v => v.Code == t.Code && v.Name == t.Name) && t.Code != c.Current.Code, "Clube de destino inválido.");
        Same(c, c.FileName);
        var copy = c.FileName;
        var tmp = Temp();
        try
        {
            var data = Path.Combine(tmp, "dados");
            var verify = Path.Combine(tmp, "verificar");
            var stage = Path.Combine(tmp, "saida");
            Directory.CreateDirectory(stage);
            var result = Path.Combine(stage, Slot(n));
            var target = Path.Combine(dir, Slot(n));
            Run("decrypt", copy, data);
            var file = Path.Combine(data, "data.dat");
            var bytes = File.ReadAllBytes(file);
            var origin = Decode(copy, bytes);
            Check(origin.Current.Code == c.Current.Code && origin.Day == c.Day, "Origem divergente.");
            CalendarFix(bytes, c.Current, t, c.Day);
            Move(bytes, c.Current, t);
            foreach (int p in offsets)
                Buffer.BlockCopy(BitConverter.GetBytes(t.Code), 0, bytes, p, 4);
            File.WriteAllBytes(file, bytes);
            var desc = Path.Combine(data, "description.dat");
            Check(new FileInfo(desc).Length == 384, "Descrição incompatível.");
            var d = new byte[384];
            string league = League(t);
            Encoding.UTF8.GetBytes("Liga Master " + n.ToString("00")).CopyTo(d, 0);
            Encoding.UTF8.GetBytes(t.Name + " / " + league + "\n" + c.Day.ToString("d'/'M'/'yyyy") + "\n" + league).CopyTo(d, 128);
            File.WriteAllBytes(desc, d);
            Run("encrypt", data, result);
            Run("decrypt", result, verify);
            foreach (var f in Directory.GetFiles(data))
                Check(Hash(f) == Hash(Path.Combine(verify, Path.GetFileName(f))), "Falha na validação de " + Path.GetFileName(f));
            var test = Decode(result, File.ReadAllBytes(Path.Combine(verify, "data.dat")));
            ValidateAgenda(bytes, t, t.LeagueId);
            Check(Human(bytes, Row(t.Code)) && !Human(bytes, Row(c.Current.Code)), "Controle divergente.");
            Check(test.Current.Code == t.Code && test.Day == c.Day, "Clube ou data divergente.");
            byte[] h;
            using (var sha = SHA256.Create())
            using (var st = File.OpenRead(result))
                h = sha.ComputeHash(st);
            foreach (string ext in c.Hashes.Keys.Where(x => x != ""))
            {
                var b = CheckExtras(copy, ext, c.Hashes[""]);
                h.CopyTo(b, 8);
                if (ext != parts[1])
                    Digest(b, b.Length - 32).CopyTo(b, b.Length - 32);
                File.WriteAllBytes(result + ext, b);
                CheckExtras(result, ext, BitConverter.ToString(h).Replace("-", ""));
            }
            Same(c, c.FileName);
            Check(Free(dir, n), "O slot foi ocupado durante o teste.");
            var created = new List<string>();
            try
            {
                foreach (var ext in c.Hashes.Keys.OrderBy(x => x == "" ? 1 : 0))
                {
                    using (var input = File.OpenRead(result + ext))
                    using (var output = new FileStream(target + ext, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        created.Add(ext);
                        input.CopyTo(output);
                        output.Flush(true);
                    }
                    Check(Hash(result + ext) == Hash(target + ext), "Erro de gravação.");
                }
            }
            catch { foreach (var ext in created) { try { if (Hash(target + ext) == Hash(result + ext)) File.Delete(target + ext); } catch { } } throw; }
            return target;
        }
        finally { Clean(tmp); }
    }
    public static string ReplaceOriginal(Career c, Team t)
    {
        int n = Number(c.FileName);
        string live = c.FileName, dir = Path.GetDirectoryName(live);
        Check(Path.GetFileName(live).Equals(Slot(n), StringComparison.OrdinalIgnoreCase), "Nome do slot inválido.");
        Same(c, live);
        var work = Path.Combine(dir, "FM17-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var replaced = new List<string>();
        bool retain = false;
        try
        {
            var f = Make(c, t, n, work);
            var r = Open(f);
            Check(r.Warning == null && r.Current.Code == t.Code && r.Day == c.Day && r.Hashes.Count == c.Hashes.Count, "Falha ao validar o novo save.");
            Same(c, live);
            try
            {
                foreach (var ext in c.Hashes.Keys.OrderBy(x => x == "" ? 1 : 0))
                {
                    Check(Hash(live + ext) == c.Hashes[ext], "O save mudou. Reabra a carreira.");
                    File.Replace(f + ext, live + ext, Path.Combine(work, "original" + ext));
                    replaced.Add(ext);
                }
                Same(r, live);
            }
            catch
            {
                retain = true;
                foreach (var ext in replaced.AsEnumerable().Reverse())
                {
                    Check(Hash(live + ext) == r.Hashes[ext], "Conflito de gravação. Verifique " + work);
                    File.Replace(Path.Combine(work, "original" + ext), live + ext, null);
                }
                Same(c, live);
                retain = false;
                throw;
            }
            return live;
        }
        finally
        {
            if (!retain)
            {
                foreach (var ext in c.Hashes.Keys)
                {
                    foreach (var name in new[] { Slot(n), "original" })
                    {
                        var file = Path.Combine(work, name + ext);
                        if (File.Exists(file))
                            File.Delete(file);
                    }
                }
                Directory.Delete(work, false);
            }
        }
    }
    public static Career InspectRemoval(string file)
    {
        file = Path.GetFullPath(file);
        string name = Path.GetFileName(file);
        Check(Regex.IsMatch(name, "^ML000000[0-9A-Fa-f]{2}$") && Number(file) <= 20 && File.Exists(file), "Selecione um slot ocupado de 1 a 20.");
        var before = Snapshot(file);
        foreach (var ext in before.Keys)
            Check((File.GetAttributes(file + ext) & FileAttributes.ReparsePoint) == 0, "Arquivo vinculado. Exclusão cancelada.");
        Career info;
        try
        {
            info = Open(file);
        }
        catch (InvalidDataException) { info = new Career { FileName = file, Hashes = before }; }
        Same(info, file);
        return info;
    }
    public static void RemoveSlot(Career info)
    {
        string file = Path.GetFullPath(info.FileName);
        int n = Number(file);
        Check(n >= 1 && n <= 20 && String.Equals(Path.GetFileName(file), Slot(n), StringComparison.OrdinalIgnoreCase) && info.Hashes.ContainsKey("") && info.Hashes.Keys.All(x => parts.Contains(x)), "Slot inválido.");
        Same(info, file);
        string folder = Path.Combine(Path.GetDirectoryName(file), "FM18-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, Slot(n));
        var moved = new List<string>();
        try
        {
            foreach (string ext in parts.Where(x => info.Hashes.ContainsKey(x)))
            {
                Check((File.GetAttributes(file + ext) & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) == 0, "Arquivo vinculado ou protegido. Exclusão cancelada.");
                File.Move(file + ext, temp + ext);
                moved.Add(ext);
            }
            Same(info, temp);
        }
        catch
        {
            try
            {
                foreach (string ext in moved.AsEnumerable().Reverse())
                    File.Move(temp + ext, file + ext);
                Directory.Delete(folder, false);
            }
            catch { throw new IOException("Não foi possível restaurar todos os arquivos. Confira " + folder); }
            throw;
        }
        try
        {
            foreach (string ext in moved)
                File.Delete(temp + ext);
            Directory.Delete(folder, false);
        }
        catch (IOException) { throw new IOException("Slot removido, mas sobraram arquivos temporários em " + folder); }
    }


}
public class Home : Form
{
    readonly Color bg = Color.FromArgb(17, 18, 21), card = Color.FromArgb(28, 30, 35), field = Color.FromArgb(41, 43, 49), ink = Color.FromArgb(249, 247, 241), muted = Color.FromArgb(190, 191, 197), gold = Color.FromArgb(247, 195, 86), edge = Color.FromArgb(60, 61, 68), warn = Color.FromArgb(255, 161, 128);
    readonly Dictionary<string, Font> faces = new Dictionary<string, Font>();
    Font Face(float size, bool bold = false)
    {
        var k = size.ToString() + "-" + bold;
        if (!faces.ContainsKey(k))
            faces[k] = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return faces[k];
    }
    class Item
    {
        public string path;
        public override string ToString()
        {
            return "Slot " + Engine.Number(path).ToString("00") + "     /     " + File.GetLastWriteTime(path).ToString("dd/MM/yyyy    HH:mm");
        }
    }
    class Vacancy
    {
        public int n; public override string ToString()
        {
            return "Slot " + n.ToString("00") + "     ·     Livre";
        }
    }
    ComboBox src, slot, group; TextBox search; ListBox teams; Button read, copy, replace, go, remove;
    Label current, day, selected, detail, note, count, pathView, actionTitle;
    Career c; string dir; bool busy, overwrite;
    T Put<T>(T x, int l, int y, int w, int h) where T : Control
    {
        x.SetBounds(l, y, w, h);
        x.Font = Face(14);
        x.BackColor = field;
        x.ForeColor = ink;
        Controls.Add(x);
        return x;
    }
    Label L(string s, int x, int y, int w, int h, float size, Color col, bool bold = false)
    {
        var l = Put(new Label(), x, y, w, h);
        l.Text = s;
        l.BackColor = Color.Transparent;
        l.ForeColor = col;
        l.Font = Face(size, bold);
        l.TextAlign = ContentAlignment.MiddleLeft;
        l.UseMnemonic = false;
        l.AutoEllipsis = true;
        return l;
    }
    Button B(string s, int x, int y, int w, int h)
    {
        var b = Put(new Button(), x, y, w, h);
        b.Text = s;
        b.Font = Face(14, true);
        b.Cursor = Cursors.Hand;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        return b;
    }
    ComboBox C(int x, int y, int w)
    {
        var z = Put(new ComboBox(), x, y, w, 32);
        z.DropDownStyle = ComboBoxStyle.DropDownList;
        z.FlatStyle = FlatStyle.Flat;
        z.Font = Face(15);
        z.IntegralHeight = false;
        z.DropDownHeight = 220;
        return z;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var fill = new SolidBrush(card))
        using (var pen = new Pen(edge))
        using (var accent = new SolidBrush(gold))
        {
            foreach (var r in new[] { new Rectangle(24, 80, 912, 98), new Rectangle(24, 194, 518, 408), new Rectangle(558, 194, 378, 408) })
            {
                e.Graphics.FillRectangle(fill, r);
                e.Graphics.DrawRectangle(pen, r);
            }
            e.Graphics.FillRectangle(accent, 24, 22, 5, 38);
            e.Graphics.DrawLine(pen, 578, 330, 916, 330);
            e.Graphics.DrawLine(pen, 578, 448, 916, 448);
        }
    }
    public Home()
    {
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Text = "Free Manager 1.9   •   Master Liga";
        BackColor = bg;
        ClientSize = new Size(960, 644);
        AutoScaleMode = AutoScaleMode.None;
        AutoScroll = true;
        AutoScrollMinSize = new Size(960, 644);
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        KeyPreview = true;
        L("FREE MANAGER", 42, 13, 255, 49, 30, gold, true);
        L("1.9", 294, 25, 55, 26, 16, muted, true);
        L("MASTER LIGA    /    PES 2021    /    GOGOSZ", 536, 12, 400, 24, 13, muted, true).TextAlign = ContentAlignment.MiddleRight;
        L("Feito por Baziels", 536, 36, 400, 26, 15, gold, true).TextAlign = ContentAlignment.MiddleRight;
        L("01    CARREIRA", 44, 91, 200, 22, 13, gold, true);
        src = C(44, 127, 243);
        src.SelectedIndexChanged += (o, e) => Reset();
        read = B("Ler carreira", 298, 122, 116, 34);
        read.BackColor = gold;
        read.ForeColor = bg;
        read.Click += async (o, e) => await Read();
        B("Abrir arquivo", 424, 122, 120, 34).Click += (o, e) => Browse();
        current = L("", 569, 97, 345, 32, 20, ink, true);
        day = L("", 570, 130, 344, 27, 14, muted);
        L("02    CLUBE DE DESTINO", 44, 210, 290, 25, 13, gold, true);
        count = L("", 338, 210, 183, 25, 13, muted);
        count.TextAlign = ContentAlignment.MiddleRight;
        L("Nome ou ID", 44, 241, 240, 22, 13, muted);
        L("País ou liga", 302, 241, 214, 22, 13, muted);
        search = Put(new TextBox(), 44, 267, 248, 30);
        search.Font = Face(16);
        search.BorderStyle = BorderStyle.FixedSingle;
        group = C(302, 267, 220);
        group.DropDownWidth = 350;
        search.TextChanged += (o, e) => Filter();
        group.SelectedIndexChanged += (o, e) => Filter();
        search.KeyDown += (o, e) => { if (e.KeyCode == Keys.Down && teams.Items.Count > 0) { teams.Focus(); teams.SelectedIndex = 0; e.SuppressKeyPress = true; } };
        teams = Put(new ListBox(), 44, 308, 478, 275);
        teams.BackColor = card;
        teams.DrawMode = DrawMode.OwnerDrawFixed;
        teams.ItemHeight = 55;
        teams.IntegralHeight = false;
        teams.BorderStyle = BorderStyle.None;
        teams.DrawItem += DrawClub;
        teams.SelectedIndexChanged += (o, e) => Preview();
        L("03    REVISAR E SALVAR", 578, 210, 335, 25, 13, gold, true);
        selected = L("", 578, 242, 338, 39, 22, ink, true);
        detail = L("", 579, 280, 336, 40, 13, muted);
        copy = B("Novo slot", 578, 347, 164, 37);
        replace = B("Substituir original", 752, 347, 164, 37);
        copy.Click += (o, e) => Mode(false);
        replace.Click += (o, e) => Mode(true);
        actionTitle = L("", 578, 396, 133, 35, 14, muted, true);
        slot = C(715, 400, 201);
        slot.SelectedIndexChanged += (o, e) => Preview();
        note = L("", 578, 454, 338, 73, 14, muted);
        go = B("", 578, 533, 338, 48);
        go.Font = Face(16, true);
        go.Click += async (o, e) => await Save();
        pathView = L("", 24, 608, 625, 29, 12, muted);
        remove = B("Excluir slot", 662, 608, 134, 29);
        remove.ForeColor = warn;
        remove.Click += async (o, e) => await DeleteSelected();
        B("Atualizar slots", 808, 608, 128, 29).Click += (o, e) => Start(dir, null);
        FormClosing += (o, e) => { if (busy) e.Cancel = true; };
        KeyDown += (o, e) => { if (e.Control && e.KeyCode == Keys.F && search.Enabled) { search.Focus(); search.SelectAll(); e.SuppressKeyPress = true; } };
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KONAMI", "eFootball PES 2021 SEASON UPDATE");
        var best = Directory.Exists(root) ? Directory.GetDirectories(root).Select(x => Path.Combine(x, "save")).Where(Directory.Exists).OrderByDescending(x => Directory.GetFiles(x, "ML*.GOGOSZ_ULTIMATE").Length).FirstOrDefault() : null;
        Start(best, null);
    }
    void DrawClub(object o, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= teams.Items.Count)
            return;
        var t = (Team)teams.Items[e.Index];
        var r = e.Bounds;
        bool on = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(on ? Color.FromArgb(65, 52, 31) : card))
            e.Graphics.FillRectangle(b, r);
        if (on)
            using (var b = new SolidBrush(gold))
                e.Graphics.FillRectangle(b, r.X, r.Y + 4, 3, r.Height - 8);
        var f = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, t.Name, Face(15, true), new Rectangle(10, r.Y + 3, r.Width - 110, 25), on ? gold : ink, f);
        TextRenderer.DrawText(e.Graphics, t.Group, Face(13), new Rectangle(10, r.Y + 27, r.Width - 105, 23), muted, f);
        TextRenderer.DrawText(e.Graphics, "ID " + t.Id, Face(12), new Rectangle(r.Width - 92, r.Y, 82, 52), on ? gold : muted, f | TextFormatFlags.Right);
    }
    async Task DeleteSelected()
    {
        var item = src.SelectedItem as Item;
        if (item == null || busy)
            return;
        string file = item.path;
        int number = Engine.Number(file);
        string label = "Slot " + number.ToString("00");
        string title = current.Text, subtitle = day.Text;
        Lock(true);
        current.Text = "Conferindo " + label + "…";
        day.Text = "Nenhum arquivo foi removido.";
        try
        {
            var info = await Task.Run(() => Engine.InspectRemoval(file));
            string club = info.Current == null ? "Não foi possível identificar o clube e a data da carreira." : info.Current.Name + "    /    " + info.Day.ToString("dd/MM/yyyy");
            string names = String.Join("\n", info.Hashes.Keys.Select(x => "   " + Path.GetFileName(file) + x).ToArray());
            string msg = label + "    •    " + club + "\n\nPasta\n" + Path.GetDirectoryName(file) + "\n\nArquivos que serão excluídos\n" + names + "\n\nExclusão permanente, sem backup e sem Lixeira.\nSaia da carreira no PES antes de confirmar.\n\nExcluir somente este slot?";
            if (MessageBox.Show(this, msg, "Excluir " + label + " definitivamente?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                current.Text = title;
                day.Text = subtitle;
                return;
            }
            current.Text = "Excluindo " + label + "…";
            day.Text = "Aguarde a atualização da lista.";
            await Task.Run(() => Engine.RemoveSlot(info));
            Start(dir, null);
            src.SelectedIndex = -1;
            Reset();
            current.Text = label + " excluído";
            day.Text = "Selecione outro slot para continuar.";
        }
        catch (Exception ex) { Start(dir, null); MessageBox.Show(this, ex.Message, "Confira a exclusão", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { Lock(false); }
    }

    void Browse()
    {
        using (var dlg = new OpenFileDialog())
        {
            dlg.Filter = "Master Liga|ML????????";
            dlg.Title = "Selecione o arquivo ML sem extensão";
            if (dir != null)
                dlg.InitialDirectory = dir;
            if (dlg.ShowDialog() == DialogResult.OK)
                Start(Path.GetDirectoryName(dlg.FileName), dlg.FileName);
        }
    }
    void Start(string path, string pick)
    {
        dir = path;
        src.Items.Clear();
        pathView.Text = dir ?? "Abra uma carreira com o botão Abrir arquivo.";
        if (dir != null && Directory.Exists(dir))
        {
            foreach (var f in Directory.GetFiles(dir, "ML*").Where(x => Regex.IsMatch(Path.GetFileName(x), "^ML000000[0-9A-Fa-f]{2}$") && Engine.Number(x) <= 20).OrderBy(x => x))
            {
                var i = src.Items.Add(new Item { path = f });
                if (String.Equals(f, pick, StringComparison.OrdinalIgnoreCase))
                    src.SelectedIndex = i;
            }
            if (src.SelectedIndex < 0 && src.Items.Count > 0)
                src.SelectedIndex = 0;
        }
        Reset();
    }
    void Reset()
    {
        c = null;
        current.Text = src.SelectedItem == null ? "Nenhum slot encontrado" : "Selecione uma carreira";
        day.Text = "Clique em Ler carreira para começar.";
        search.Clear();
        teams.Items.Clear();
        group.Items.Clear();
        count.Text = "";
        slot.Items.Clear();
        remove.Enabled = read.Enabled = src.SelectedItem != null;
        search.Enabled = group.Enabled = false;
        Mode(false);
    }
    void Mode(bool same)
    {
        overwrite = same;
        copy.BackColor = same ? field : gold;
        copy.ForeColor = same ? ink : bg;
        replace.BackColor = same ? gold : field;
        replace.ForeColor = same ? bg : ink;
        slot.Visible = !same;
        actionTitle.Width = same ? 335 : 133;
        actionTitle.Text = same && c != null ? "Substituir o slot " + Engine.Number(c.FileName).ToString("00") : "Slot livre";
        Preview();
    }
    void Lock(bool on)
    {
        busy = on;
        Enabled = !on;
        UseWaitCursor = on;
    }
    async Task Read()
    {
        var item = src.SelectedItem as Item;
        if (item == null)
            return;
        Reset();
        Lock(true);
        current.Text = "Lendo carreira…";
        day.Text = "Verificando os arquivos do slot";
        try
        {
            var result = await Task.Run(() => Engine.Open(item.path));
            current.Text = result.Current.Name;
            day.Text = result.Day.ToString("dd/MM/yyyy") + "    /    " + result.Current.Group;
            group.Items.Add("Todas as ligas");
            group.Items.AddRange(result.Teams.Select(x => x.Group).Distinct().OrderBy(x => x).Cast<object>().ToArray());
            group.SelectedIndex = 0;
            for (int i = 1; i <= 20; i++)
                if (Engine.Free(dir, i))
                    slot.Items.Add(new Vacancy { n = i });
            if (slot.Items.Count > 0)
                slot.SelectedIndex = 0;
            c = result;
            search.Enabled = group.Enabled = true;
            Filter();
            Mode(false);
        }
        catch (Exception ex) { Reset(); MessageBox.Show(ex.Message, "Falha na leitura"); }
        finally { Lock(false); }
        search.Focus();
    }
    static string Fold(string s)
    {
        return new string(s.Normalize(NormalizationForm.FormD).Where(x => CharUnicodeInfo.GetUnicodeCategory(x) != UnicodeCategory.NonSpacingMark).ToArray()).ToUpperInvariant();
    }
    void Filter()
    {
        if (c == null)
            return;
        string key = Fold(search.Text.Trim());
        teams.BeginUpdate();
        teams.Items.Clear();
        var list = c.Teams.Where(t => (group.SelectedIndex <= 0 || t.Group == (string)group.SelectedItem) && (key == "" || (t.Search ?? (t.Search = Fold(t.ToString()))).Contains(key))).ToArray();
        teams.Items.AddRange(list);
        if (list.Length == 1)
            teams.SelectedIndex = 0;
        teams.EndUpdate();
        count.Text = list.Length == 1 ? "1 clube" : list.Length + " clubes";
        Preview();
    }
    int Number()
    {
        return overwrite && c != null ? Engine.Number(c.FileName) : slot.SelectedItem == null ? 0 : ((Vacancy)slot.SelectedItem).n;
    }
    void Preview()
    {
        var t = teams.SelectedItem as Team;
        int n = Number();
        copy.Enabled = replace.Enabled = slot.Enabled = c != null && c.Warning == null;
        selected.Text = t == null ? "Escolha o novo clube" : t.Name;
        detail.Text = t == null ? "Pesquise pelo nome ou filtre pela liga." : t.Group + "\n" + t.Fixtures + " partidas em aberto";
        go.Enabled = t != null && c != null && c.Warning == null && n > 0;
        go.Text = overwrite ? "Substituir original" : "Salvar em novo slot";
        go.BackColor = go.Enabled ? gold : edge;
        go.ForeColor = bg;
        note.ForeColor = overwrite || c != null && c.Warning != null ? warn : muted;
        note.Text = c == null ? "Leia a carreira para ver os slots disponíveis." : c.Warning ?? (n == 0 ? "Sem slot livre. Para usar o atual, selecione Substituir original." : overwrite ? "O save atual será substituído sem backup. Não será possível desfazer." : n > 10 ? "O original será mantido. Acima do slot 10, o GOGOSZ pode desatualizar os extras ao salvar." : "O slot original será mantido. A nova carreira começa no mesmo dia.");
    }
    async Task Save()
    {
        var t = teams.SelectedItem as Team;
        var old = c;
        int n = Number();
        bool same = overwrite;
        if (old == null || t == null || n == 0 || old.Warning != null)
            return;
        string title = same ? "Substituir o slot " + n + " sem backup?" : "Salvar no slot livre " + n + "?";
        string msg = old.Current.Name + "  →  " + t.Name + "\n" + old.Day.ToString("dd/MM/yyyy") + "\n\n" + (same ? "O slot " + n + " será substituído. Esta operação não pode ser desfeita." : "O slot " + Engine.Number(old.FileName) + " continuará intacto.") + "\n\nSaia da carreira no PES antes de confirmar.";
        if (MessageBox.Show(msg, title, MessageBoxButtons.YesNo, same ? MessageBoxIcon.Warning : MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        Lock(true);
        current.Text = "Validando a troca…";
        day.Text = "Não salve nem carregue no PES.";
        try
        {
            var file = await Task.Run(() => same ? Engine.ReplaceOriginal(old, t) : Engine.Make(old, t, n, dir));
            Start(dir, file);
            current.Text = t.Name;
            day.Text = "Slot " + n.ToString("00") + " salvo   /   " + old.Day.ToString("dd/MM/yyyy");
            MessageBox.Show("Carregue o slot " + n + " no PES.\n" + t.Name + "    ·    " + old.Day.ToString("dd/MM/yyyy") + "\n\n" + (same ? "Original substituído sem backup." : "Original preservado."), "Troca gravada");
        }
        catch (Exception ex) { Start(dir, old.FileName); MessageBox.Show(ex.Message, "Troca interrompida"); }
        finally { Lock(false); }
    }
    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Home());
    }
}

