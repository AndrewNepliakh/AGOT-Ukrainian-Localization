
using System.Text;
using System.Text.Json;
using System.Reflection;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

internal static class Program
{
    const string GameApp = "AGameOfThronesTheBoardGame.app";
    const string Data = GameApp + "/Contents/Resources/Data/";
    const string BackupName = "Localization_Backup";
    const string Marker = "AGoT_UA_manifest.json";
    const string InstallerName = "AGoT_UA";

    const string PrefsDomain = "com.direwolfdigital.iron";
    const string SavedLocale = "SavedLocale";
    const string UseDeviceLocale = "UseDeviceLocale";

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("AGoT UA — українізатор A Game of Thrones: The Board Game");
        Console.WriteLine("macOS Edition");
        Console.WriteLine();

        try
        {
            if (!OperatingSystem.IsMacOS())
                throw new Exception("Цей інсталятор призначений для macOS.");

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
        bool restore = false;
        string? customPath = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--restore":
                    restore = true;
                    break;

                case "--game-path" when i + 1 < args.Length:
                    customPath = args[++i];
                    break;

                default:
                    throw new Exception(
                        $"Використання: {InstallerName} [--restore] [--game-path PATH]"
                    );
            }
        }

        string root = FindGame(customPath);

        Console.WriteLine("Папка гри:");
        Console.WriteLine(root);
        Console.WriteLine();

        EnsureGameClosed();

        string backup = Path.Combine(root, BackupName);
        string markerPath = Path.Combine(backup, Marker);

        if (restore)
            return Restore(root, backup, markerPath);

        if (Directory.Exists(backup))
            throw new Exception(
                "Резервна копія вже існує. Спочатку виконайте --restore."
            );

        return Install(root, backup, markerPath);
    }

    static string FindGame(string? customPath)
    {
        if (customPath != null)
        {
            string path = Path.GetFullPath(customPath);

            if (IsGameDirectory(path))
                return path;

            throw new Exception("Гру не знайдено: " + path);
        }

        string home = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile
        );

        string steamPath = Path.Combine(
            home,
            "Library",
            "Application Support",
            "Steam",
            "steamapps",
            "common",
            "A Game of Thrones The Board Game"
        );

        string[] candidates =
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory(),
            steamPath
        };

        foreach (string candidate in candidates)
        {
            if (IsGameDirectory(candidate))
                return Path.GetFullPath(candidate);
        }

        throw new Exception(
            "Гру не знайдено. Вкажіть шлях за допомогою --game-path."
        );
    }

    static bool IsGameDirectory(string root)
    {
        return Directory.Exists(Path.Combine(root, GameApp))
            && File.Exists(Path.Combine(
                root, Data, "Managed", "iron-client.dll"
            ));
    }

    static void EnsureGameClosed()
    {
        var result = Execute(
            "/usr/bin/pgrep",
            "-f",
            GameApp + "/Contents/MacOS/"
        );

        if (result.ExitCode == 0)
            throw new Exception("Закрийте гру перед продовженням.");

        if (result.ExitCode != 1)
            throw new Exception("Не вдалося перевірити стан гри.");
    }

    static int Install(
        string root,
        string backup,
        string markerPath)
    {
        string temp = CreateTempDirectory();
        var touched = new List<Entry>();

        Preferences? previousPrefs = null;
        bool prefsTouched = false;
        bool backupCreated = false;

        try
        {
            string payload = Path.Combine(temp, "payload");
            string zip = Path.Combine(temp, "payload.zip");
            string xdelta = Path.Combine(temp, "xdelta3");
            string staged = Path.Combine(temp, "staged");

            Directory.CreateDirectory(payload);
            Directory.CreateDirectory(staged);

            ExtractResource("AGoT.Payload.zip", zip);
            ZipFile.ExtractToDirectory(zip, payload);

            ExtractResource("AGoT.xdelta3", xdelta);

            if (OperatingSystem.IsMacOS())
            {
                File.SetUnixFileMode(
                    xdelta,
                    UnixFileMode.UserRead |
                    UnixFileMode.UserWrite |
                    UnixFileMode.UserExecute
                );
            }

            var manifest = JsonSerializer.Deserialize<List<string>>(
                File.ReadAllText(
                    Path.Combine(payload, "generated_files.json")
                )
            ) ?? throw new Exception("Порожній маніфест.");

            var entries = manifest.Select(s =>
                s.EndsWith(".xdelta", StringComparison.Ordinal)
                    ? new Entry(s[..^7], "patch")
                    : new Entry(s, "new")
            ).ToList();

            Validate(entries);

            foreach (var entry in entries)
            {
                string target = SafePath(root, entry.Path);
                string output = SafePath(staged, entry.Path);

                string source = SafePath(
                    payload,
                    entry.Path +
                    (entry.Kind == "patch" ? ".xdelta" : "")
                );

                if (!File.Exists(source))
                    throw new Exception(
                        "Відсутній файл пакета: " + entry.Path
                    );

                if (entry.Kind == "patch" && !File.Exists(target))
                    throw new Exception(
                        "Відсутній оригінальний файл: " + entry.Path
                    );

                if (entry.Kind == "new" && Path.Exists(target))
                    throw new Exception(
                        "Файл уже існує: " + entry.Path
                    );

                Directory.CreateDirectory(
                    Path.GetDirectoryName(output)!
                );

                if (entry.Kind == "patch")
                {
                    Console.WriteLine("Перевірка: " + entry.Path);

                    var result = Execute(
                        xdelta,
                        "-d", "-f", "-s",
                        target, source, output
                    );

                    if (result.ExitCode != 0 || !File.Exists(output))
                        throw new Exception(
                            "Патч не підходить до версії гри: "
                            + entry.Path + "\n" + result.Error
                        );
                }
                else
                {
                    File.Copy(source, output);
                }
            }

            previousPrefs = ReadPreferences();

            Directory.CreateDirectory(backup);
            backupCreated = true;

            foreach (var entry in entries.Where(e => e.Kind == "patch"))
            {
                CopyVerified(
                    SafePath(root, entry.Path),
                    SafePath(backup, entry.Path)
                );
            }

            var state = new BackupState(entries, previousPrefs);

            File.WriteAllText(
                markerPath,
                JsonSerializer.Serialize(
                    state,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    }
                )
            );

            foreach (var entry in entries)
            {
                touched.Add(entry);

                CopyVerified(
                    SafePath(staged, entry.Path),
                    SafePath(root, entry.Path)
                );

                Console.WriteLine("Встановлено: " + entry.Path);
            }

            prefsTouched = true;

            WritePreference(SavedLocale, 26);
            WritePreference(UseDeviceLocale, 0);

            Console.WriteLine();
            Console.WriteLine("Мову гри встановлено: українська.");
            Console.WriteLine("Українську локалізацію встановлено.");
            Console.WriteLine("Російська мова також доступна в налаштуваннях.");
            Console.WriteLine($"Для видалення запустіть {InstallerName} --restore");

            return 0;
        }
        catch
        {
            bool rollbackOk = true;

            foreach (var entry in touched.AsEnumerable().Reverse())
            {
                try
                {
                    string dest = SafePath(root, entry.Path);

                    if (entry.Kind == "patch")
                    {
                        CopyVerified(
                            SafePath(backup, entry.Path),
                            dest
                        );
                    }
                    else if (File.Exists(dest))
                    {
                        File.Delete(dest);
                    }
                }
                catch (Exception ex)
                {
                    rollbackOk = false;
                    Console.Error.WriteLine(
                        "Не вдалося відкотити: "
                        + entry.Path + ": " + ex.Message
                    );
                }
            }

            if (prefsTouched && previousPrefs != null)
            {
                try
                {
                    RestorePreferences(previousPrefs);
                }
                catch (Exception ex)
                {
                    rollbackOk = false;
                    Console.Error.WriteLine(ex.Message);
                }
            }

            if (rollbackOk && backupCreated)
                TryDeleteDirectory(backup);

            throw;
        }
        finally
        {
            TryDeleteDirectory(temp);
        }
    }

    static int Restore(
        string root,
        string backup,
        string markerPath)
    {
        if (!File.Exists(markerPath))
            throw new Exception(
                "Не знайдено резервну копію цієї установки."
            );

        var state = JsonSerializer.Deserialize<BackupState>(
            File.ReadAllText(markerPath)
        ) ?? throw new Exception(
            "Пошкоджено маніфест резервної копії."
        );

        Validate(state.Entries);

        foreach (var entry in state.Entries.Where(e => e.Kind == "patch"))
        {
            if (!File.Exists(SafePath(backup, entry.Path)))
                throw new Exception(
                    "Відсутня резервна копія: " + entry.Path
                );
        }

        string temp = CreateTempDirectory();

        var snapshots = new Dictionary<string, bool>();
        var touched = new List<Entry>();

        Preferences currentPrefs = ReadPreferences();
        bool prefsTouched = false;
        bool keepTemp = false;

        try
        {
            foreach (var entry in state.Entries)
            {
                string target = SafePath(root, entry.Path);
                bool exists = File.Exists(target);

                snapshots.Add(entry.Path, exists);

                if (exists)
                {
                    CopyVerified(
                        target,
                        SafePath(temp, entry.Path)
                    );
                }
            }

            foreach (var entry in state.Entries)
            {
                string dest = SafePath(root, entry.Path);

                touched.Add(entry);

                if (entry.Kind == "patch")
                {
                    CopyVerified(
                        SafePath(backup, entry.Path),
                        dest
                    );
                }
                else if (File.Exists(dest))
                {
                    File.Delete(dest);
                }

                Console.WriteLine("Відновлено: " + entry.Path);
            }

            prefsTouched = true;
            RestorePreferences(state.Preferences);
        }
        catch
        {
            foreach (var entry in touched.AsEnumerable().Reverse())
            {
                try
                {
                    string dest = SafePath(root, entry.Path);

                    if (snapshots[entry.Path])
                    {
                        CopyVerified(
                            SafePath(temp, entry.Path),
                            dest
                        );
                    }
                    else if (File.Exists(dest))
                    {
                        File.Delete(dest);
                    }
                }
                catch (Exception ex)
                {
                    keepTemp = true;
                    Console.Error.WriteLine(
                        "Помилка відкату: " + ex.Message
                    );
                }
            }

            if (prefsTouched)
            {
                try
                {
                    RestorePreferences(currentPrefs);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.Message);
                }
            }

            if (keepTemp)
                Console.Error.WriteLine(
                    "Тимчасова резервна копія: " + temp
                );

            throw;
        }
        finally
        {
            if (!keepTemp)
                TryDeleteDirectory(temp);
        }

        Directory.Delete(backup, true);

        Console.WriteLine();
        Console.WriteLine("Оригінальні файли відновлено.");
        Console.WriteLine("Попередні мовні налаштування відновлено.");

        return 0;
    }

    static Preferences ReadPreferences()
    {
        return new Preferences(
            ReadPreference(SavedLocale),
            ReadPreference(UseDeviceLocale)
        );
    }

    static int? ReadPreference(string key)
    {
        var result = Execute(
            "/usr/bin/defaults",
            "read", PrefsDomain, key
        );

        if (result.ExitCode != 0)
        {
            if (result.Error.Contains(
                    "does not exist",
                    StringComparison.OrdinalIgnoreCase))
                return null;

            throw new Exception(
                "Не вдалося прочитати налаштування: "
                + key + "\n" + result.Error
            );
        }

        if (int.TryParse(result.Output.Trim(), out int value))
            return value;

        throw new Exception(
            "Невідомий формат налаштування: " + key
        );
    }

    static void WritePreference(string key, int value)
    {
        var result = Execute(
            "/usr/bin/defaults",
            "write", PrefsDomain, key,
            "-int",
            value.ToString(
                System.Globalization.CultureInfo.InvariantCulture
            )
        );

        if (result.ExitCode != 0)
            throw new Exception(
                "Не вдалося записати налаштування: "
                + key + "\n" + result.Error
            );

        if (ReadPreference(key) != value)
            throw new Exception(
                "Перевірка налаштування не пройшла: " + key
            );
    }

    static void RestorePreference(string key, int? value)
    {
        if (value.HasValue)
        {
            WritePreference(key, value.Value);
            return;
        }

        if (ReadPreference(key) == null)
            return;

        var result = Execute(
            "/usr/bin/defaults",
            "delete", PrefsDomain, key
        );

        if (result.ExitCode != 0 || ReadPreference(key) != null)
            throw new Exception(
                "Не вдалося видалити налаштування: " + key
            );
    }

    static void RestorePreferences(Preferences preferences)
    {
        RestorePreference(
            SavedLocale,
            preferences.SavedLocale
        );

        RestorePreference(
            UseDeviceLocale,
            preferences.UseDeviceLocale
        );
    }

    static CommandResult Execute(
        string executable,
        params string[] arguments)
    {
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        info.Environment["LC_ALL"] = "C";

        foreach (string argument in arguments)
            info.ArgumentList.Add(argument);

        using var process = Process.Start(info)
            ?? throw new Exception(
                "Не вдалося запустити: " + executable
            );

        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        process.WaitForExit();

        return new CommandResult(
            process.ExitCode,
            stdout.GetAwaiter().GetResult(),
            stderr.GetAwaiter().GetResult()
        );
    }

    static void CopyVerified(string source, string destination)
    {
        Directory.CreateDirectory(
            Path.GetDirectoryName(destination)!
        );

        File.Copy(source, destination, true);

        using var original = File.OpenRead(source);
        using var copied = File.OpenRead(destination);

        if (!SHA256.HashData(original).SequenceEqual(
                SHA256.HashData(copied)))
        {
            throw new IOException(
                "Перевірка записаного файлу не пройшла: "
                + destination
            );
        }
    }

    static void ExtractResource(string resource, string dest)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(resource)
            ?? throw new Exception(
                "Відсутній вбудований ресурс: " + resource
            );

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
            throw new Exception(
                "Недопустимий шлях у маніфесті: " + relative
            );
        }

        string baseFull =
            Path.TrimEndingDirectorySeparator(
                Path.GetFullPath(baseDir)
            ) + Path.DirectorySeparatorChar;

        string full = Path.GetFullPath(
            Path.Combine(baseDir, relative)
        );

        if (!full.StartsWith(baseFull, StringComparison.Ordinal))
            throw new Exception("Шлях за межами папки гри.");

        return full;
    }

    static void Validate(List<Entry> entries)
    {
        if (entries.Count == 0)
            throw new Exception("Порожній маніфест.");

        if (entries.Select(e => e.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() != entries.Count)
        {
            throw new Exception("Дублікати файлів у маніфесті.");
        }

        foreach (var entry in entries)
        {
            if (entry.Kind is not ("patch" or "new"))
                throw new Exception("Невідомий тип файлу.");

            SafePath(Path.GetTempPath(), entry.Path);
        }
    }

    static string CreateTempDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "AGoT_UA_" + Guid.NewGuid().ToString("N")
        );

        Directory.CreateDirectory(path);
        return path;
    }

    static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                "Не вдалося видалити папку: "
                + path + "\n" + ex.Message
            );
        }
    }

    record Entry(string Path, string Kind);

    record Preferences(
        int? SavedLocale,
        int? UseDeviceLocale
    );

    record BackupState(
        List<Entry> Entries,
        Preferences Preferences
    );

    record CommandResult(
        int ExitCode,
        string Output,
        string Error
    );
}
