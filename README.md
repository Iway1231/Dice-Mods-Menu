# Dice Mods Menu

Меню модифікацій для гри **Dice Kingdoms**: вмикайте й вимикайте моди прямо з головного меню.

![Меню модифікацій](docs/menu.jpg)

## Що додає

- **Кнопка «Модифікації»** в головному меню. У матчі її немає.
- **Список усіх модів** із теки `BepInEx/plugins` з перемикачем біля кожного. Нові моди з'являються в ньому самі.
- **Залежності**: мод, без якого не працює інший увімкнений, вимкнути не можна, а разом із модом вмикається й те, що йому потрібне.

Саме меню і ModCore завжди ввімкнені.

## Як це працює

Вимкнений мод не видаляється: до його файлу дописується `.off`, і гра його не завантажує. Налаштування лишаються. Зміни діють після перезапуску гри.

## Встановлення

Потрібні Dice Kingdoms v1.0.4 і BepInEx 6 (IL2CPP, перевірено з be.791). Покладіть [`release/DiceModsMenu.dll`](release/DiceModsMenu.dll) у `BepInEx/plugins` і запустіть гру. ModCore для цього мода не потрібен.

На сам матч меню не впливає, тож мати його всім гравцям не обов'язково. Але набір модів, які змінюють матч, у всіх має бути однаковий.

## Збірка

```
dotnet build src -c Release -p:GameDir="шлях/до/Dice-Kingdoms"
```

---

**English:** adds a "Mods" button to the main menu of Dice Kingdoms with a switch for every installed BepInEx plugin. A mod is switched off by renaming its file to `*.dll.off`; nothing is deleted, changes work after a restart. The menu itself and ModCore stay on. Requires BepInEx 6 (IL2CPP). Unofficial fan mod, contains no game files. Made with the help of AI (Claude).
