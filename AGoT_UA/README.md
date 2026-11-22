# AGOT-Ukrainian-Localization — проєкт AGoT_UA для Rider

Інсталятор **української локалізації** гри *A Game of Thrones: The Board Game — Digital Edition*.

## Розташування

```text
AGOT-Ukrainian-Localization/
├── generated_files.json
├── AGameOfThronesTheBoardGame_Data/  (лише нові файли та .xdelta)
└── AGoT_UA/
    ├── AGoT_UA.csproj
    ├── Program.cs
    ├── build.ps1
    ├── AGoT_UA.ico (нова іконка UA)
    └── xdelta3.exe
```

## Збирання

1. Спочатку оновіть `generated_files.json` і патчі в `AGOT-Ukrainian-Localization`. Генеруйте `.xdelta` **на основі оригінальних файлів Steam**, а не вже локалізованої гри.
2. Відкрийте `AGoT_UA.csproj` у Rider.
3. У терміналі проєкту виконайте:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```

4. Готовий інсталятор: `publish/AGoT_UA.exe`.
5. Розмістіть його поруч із `AGameOfThronesTheBoardGame.exe` та запустіть.
6. Щоб відновити оригінальні файли, виконайте `AGoT_UA.exe --restore` у CMD.

## Принцип роботи

- Встановлюються файли з `generated_files.json`; у C# немає списку патчів, заданого вручну.
- Українська мова за замовчуванням задається **ігровими патчами**, а не самим інсталятором.
- Резервні копії оригінальних файлів, які змінюються, зберігаються в `Localization_Backup`.
- Патчі застосовуються лише до відповідної оригінальної версії гри.

## Залежності для збирання

Windows, .NET 8 SDK; Rider необов'язковий. `xdelta3.exe` має бути в папці проєкту або за шляхом `C:\Tools\xdelta3\xdelta3.exe`.

Кінцевому користувачеві не потрібно окремо встановлювати .NET і xdelta3.

**Не публікуйте** оригінальні DLL та assets гри. У GitHub зберігайте лише патчі, нові файли локалізації, вихідний код інсталятора та документацію. Готовий EXE розміщуйте в Releases.

## Імена та сумісність

- Репозиторій: `AGOT-Ukrainian-Localization`.
- Проєкт Rider, збірка .NET і виконуваний файл: `AGoT_UA`.
- Резервна копія: `Localization_Backup`.
- Українська локалізація — основна, російська — додаткова.
- Оригінальні ігрові DLL (`core-localization.dll`, `iron-client.dll`) **не перейменовувати**: гра очікує саме ці назви. Вони змінюються лише через `.xdelta`-патчі.
- `Payload.zip` створюється скриптом `build.ps1` із наявних патчів; без `generated_files.json` і файлів патчів збирання неможливе.
