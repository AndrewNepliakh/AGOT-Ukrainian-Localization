using Microsoft.Win32;

using System.Text;
using System.Text.Json;
using System.Reflection;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

internal static class Program
{
    const string Data = "AGameOfThronesTheBoardGame_Data/";
    const string BackupName = "Localization_Backup";
    const string Marker = "AGoT_UA_manifest.json";
    const string InstallerName = "AGoT_UA.exe";

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("AGoT UA — українізатор A Game of Thrones: The Board Game");

        try
        {
            return Run(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("ПОМИЛКА: " + ex.Message);
            return 1;
        }
        finally
        {
            if (!Console.IsInputRedirected)
            {
                Console.WriteLine("Натисніть Enter для виходу...");
                Console.ReadLine();
            }
        }
    }

    static int Run(string[] args)
    {
        if (args.Length > 1 || (args.Length == 1 && args[0] != "--restore"))
            throw new Exception($"Використання: {InstallerName} [--restore]");

        bool restore = args.Length == 1;
        string root = AppContext.BaseDirectory;

        if (!File.Exists(Path.Combine(root, "AGameOfThronesTheBoardGame.exe")))
            throw new Exception($"Розмістіть {InstallerName} поруч із AGameOfThronesTheBoardGame.exe.");

        string backup = Path.Combine(root, BackupName);
        string markerPath = Path.Combine(backup, Marker);

        if (restore)
        {
            if (!File.Exists(markerPath))
                throw new Exception("Не знайдено резервну копію цієї установки.");

            var entries = JsonSerializer.Deserialize<List<Entry>>(
                File.ReadAllText(markerPath)
            ) ?? throw new Exception("Пошкоджено маніфест резервної копії.");

            Validate(entries);

            foreach (var entry in entries.Where(e => e.Kind == "patch"))
            {
                if (!File.Exists(SafePath(backup, entry.Path)))
                    throw new Exception("Відсутня резервна копія: " + entry.Path);
            }

            foreach (var entry in entries)
            {
                var dest = SafePath(root, entry.Path);

                if (entry.Kind == "patch")
                    File.Copy(SafePath(backup, entry.Path), dest, true);
                else if (File.Exists(dest))
                    File.Delete(dest);

                Console.WriteLine("Відновлено: " + entry.Path);
            }

            Directory.Delete(backup, true);
            Console.WriteLine("Оригінальні файли відновлено.");

            return 0;
        }

        if (Directory.Exists(backup))
            throw new Exception("Резервна копія вже існує. Спочатку виконайте --restore.");

        string temp = Path.Combine(
            Path.GetTempPath(),
            "AGoT_UA_" + Guid.NewGuid().ToString("N")
        );

        Directory.CreateDirectory(temp);

        try
        {
            var payload = Path.Combine(temp, "payload");
            Directory.CreateDirectory(payload);

            ExtractResource(
                "AGoT.Payload.zip",
                Path.Combine(temp, "payload.zip")
            );

            ZipFile.ExtractToDirectory(
                Path.Combine(temp, "payload.zip"),
                payload
            );

            string xdelta = Path.Combine(temp, "xdelta3.exe");
            ExtractResource("AGoT.xdelta3.exe", xdelta);

            var manifest = JsonSerializer.Deserialize<List<string>>(
                File.ReadAllText(Path.Combine(payload, "generated_files.json"))
            ) ?? throw new Exception("Порожній маніфест.");

            var entries = manifest.Select(s =>
                s.EndsWith(".xdelta", StringComparison.OrdinalIgnoreCase)
                    ? new Entry(s[..^7], "patch")
                    : new Entry(s, "new")
            ).ToList();

            Validate(entries);

            if (entries.Count == 0)
                throw new Exception("Немає файлів для встановлення.");

            var staged = Path.Combine(temp, "staged");
            Directory.CreateDirectory(staged);

            // Prepare and verify every file before changing the game.
            foreach (var entry in entries)
            {
                string target = SafePath(root, entry.Path);
                string output = SafePath(staged, entry.Path);

                string source = SafePath(
                    payload,
                    entry.Path + (entry.Kind == "patch" ? ".xdelta" : "")
                );

                if (!File.Exists(source))
                    throw new Exception("Відсутній файл пакета: " + entry.Path);

                if (entry.Kind == "patch" && !File.Exists(target))
                    throw new Exception("Відсутній оригінальний файл: " + entry.Path);

                if (entry.Kind == "new" && File.Exists(target))
                    throw new Exception("Файл уже існує: " + entry.Path);

                Directory.CreateDirectory(Path.GetDirectoryName(output)!);

                if (entry.Kind == "patch")
                {
                    Console.WriteLine("Перевірка: " + entry.Path);

                    using var p = Process.Start(new ProcessStartInfo(xdelta)
                    {
                        ArgumentList = { "-d", "-f", "-s", target, source, output },
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }) ?? throw new Exception("Не вдалося запустити xdelta3.");

                    p.WaitForExit();

                    if (p.ExitCode != 0 || !File.Exists(output))
                        throw new Exception(
                            "Патч не підходить до версії гри: " + entry.Path
                        );
                }
                else
                {
                    File.Copy(source, output);
                }
            }

            // Back up original files.
            Directory.CreateDirectory(backup);

            foreach (var entry in entries.Where(e => e.Kind == "patch"))
            {
                var dest = SafePath(backup, entry.Path);

                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(SafePath(root, entry.Path), dest);
            }

            File.WriteAllText(
                markerPath,
                JsonSerializer.Serialize(entries)
            );

            var touched = new List<Entry>();

            try
            {
                foreach (var entry in entries)
                {
                    string dest = SafePath(root, entry.Path);

                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

                    // Record before copying to support partial-copy rollback.
                    touched.Add(entry);

                    File.Copy(SafePath(staged, entry.Path), dest, true);

                    if (!SHA256.HashData(File.ReadAllBytes(dest)).SequenceEqual(
                            SHA256.HashData(
                                File.ReadAllBytes(SafePath(staged, entry.Path))
                            )))
                    {
                        throw new IOException(
                            "Перевірка записаного файлу не пройшла: " + entry.Path
                        );
                    }

                    Console.WriteLine("Встановлено: " + entry.Path);
                }
            }
            catch
            {
                foreach (var entry in touched.AsEnumerable().Reverse())
                {
                    try
                    {
                        var dest = SafePath(root, entry.Path);

                        if (entry.Kind == "patch")
                            File.Copy(SafePath(backup, entry.Path), dest, true);
                        else if (File.Exists(dest))
                            File.Delete(dest);
                    }
                    catch (Exception e)
                    {
                        Console.Error.WriteLine(
                            "Не вдалося відкотити " + entry.Path + ": " + e.Message
                        );
                    }
                }

                // Keep backups for manual recovery if anything fails.
                throw;
            }

            Console.WriteLine();
            // Set Ukrainian for the current Windows user after a successful installation.
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    using var key = Registry.CurrentUser.OpenSubKey(
                        @"SOFTWARE\Dire Wolf Digital\A Game of Thrones_ The Board Game",
                        writable: true);

                    if (key != null)
                    {
                        key.SetValue("SavedLocale_h2388595624", 0, RegistryValueKind.DWord);
                        Console.WriteLine("Мову гри встановлено: українська.");
                    }
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("УВАГА: Не вдалося змінити збережену мову: " + e.Message);
                Console.Error.WriteLine("За потреби виберіть українську мову в налаштуваннях гри.");
            }

            Console.WriteLine("Українську локалізацію встановлено. Російська мова також доступна в налаштуваннях.");
            Console.WriteLine($"Для видалення запустіть {InstallerName} --restore");

            return 0;
        }
        finally
        {
            try
            {
                Directory.Delete(temp, true);
            }
            catch
            {
                // Ignore temporary cleanup errors.
            }
        }
    }

    static void ExtractResource(string resource, string dest)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(resource)
            ?? throw new Exception("Відсутній вбудований ресурс: " + resource);

        using var output = File.Create(dest);
        stream.CopyTo(output);
    }

    static string SafePath(string baseDir, string relative)
    {
        if (!relative.StartsWith(Data, StringComparison.Ordinal)
            || relative.Contains('\\')
            || relative.Split('/').Any(p => p is ".." or "" or ".")
            || Path.IsPathRooted(relative))
        {
            throw new Exception("Недопустимий шлях у маніфесті: " + relative);
        }

        string baseFull =
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDir))
            + Path.DirectorySeparatorChar;

        string full = Path.GetFullPath(
            Path.Combine(
                baseDir,
                relative.Replace('/', Path.DirectorySeparatorChar)
            )
        );

        if (!full.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Шлях за межами папки гри.");

        return full;
    }

    static void Validate(List<Entry> entries)
    {
        if (entries.Select(e => e.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != entries.Count)
        {
            throw new Exception("Дублікати файлів у маніфесті.");
        }

        foreach (var e in entries)
        {
            if (e.Kind is not ("patch" or "new"))
                throw new Exception("Невідомий тип файлу.");

            SafePath(Path.GetTempPath(), e.Path);
        }
    }

    record Entry(string Path, string Kind);
}
