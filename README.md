# A Game of Thrones: The Board Game — Українська локалізація

Українізатор для **A Game of Thrones: The Board Game – Digital Edition (Steam)**.

## Встановлення

1. Розпакуйте архів `AGoT_UA_x64.zip`.
2. Відкрийте **Steam → Бібліотека → A Game of Thrones: The Board Game → Керування → Переглянути локальні файли**.
3. Скопіюйте `AGoT_UA.exe` до папки гри, поруч із `AGameOfThronesTheBoardGame.exe`.
4. Запустіть `AGoT_UA.exe`.
5. Дочекайтеся повідомлення про успішне встановлення.

Приклад розташування:

```text
C:\Program Files (x86)\Steam\steamapps\common\A Game of Thrones The Board Game\
├── AGameOfThronesTheBoardGame.exe
├── AGameOfThronesTheBoardGame_Data\
└── AGoT_UA.exe
```

**Важливо:** українізатор встановлюється на оригінальну, незмінену версію гри.

## Відновлення оригінальної гри

1. Відкрийте CMD у папці гри.
2. Виконайте команду:

```cmd
AGoT_UA.exe --restore
```

Оригінальні файли буде відновлено з папки `Localization_Backup`, а файли українізатора — видалено.

**Не видаляйте `Localization_Backup` до відновлення гри.**

## Системні вимоги

- Windows 10/11 (64-bit).
- Оригінальна Steam-версія гри.
- Додаткові програми не потрібні.

## Можливі помилки

- **Розмістіть AGoT_UA.exe поруч із AGameOfThronesTheBoardGame.exe** — інсталятор запущено не з папки гри.
- **Патч не підходить до версії гри** — файли гри відрізняються від підтримуваної версії.
- **Резервна копія вже існує** — українізатор уже встановлювали. Спочатку відновіть оригінальні файли за допомогою `--restore`.

## Посилання

Вихідний код та оновлення: https://github.com/AndrewNepliakh/AGOT-Ukrainian-Localization

*Неофіційна фанатська локалізація. Проєкт не пов’язаний із розробниками та видавцем гри.*
