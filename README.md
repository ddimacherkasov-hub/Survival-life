# Survival life

Гра на Unity з 3D-моделями з Meshy AI. План розробки — у [ROADMAP.md](ROADMAP.md).

## Перед першим клоном (кожен робить один раз)

1. Встановити Git (у Git для Windows LFS уже вбудований).
2. Виконати в терміналі:
   ```
   git lfs install
   ```
3. Клонувати репо:
   ```
   git clone https://github.com/ddimacherkasov-hub/Survival-life.git
   ```

## Правила роботи

- **Одна версія Unity у всіх.** Версія записана в `ProjectSettings/ProjectVersion.txt`. Відкривати проєкт тільки в ній.
- Unity-проєкт лежить у корені репозиторію (папки `Assets/`, `Packages/`, `ProjectSettings/`).
- У Unity: *Edit → Project Settings → Editor* → **Version Control: Visible Meta Files**, **Asset Serialization: Force Text** (у нових версіях це вже за замовчуванням).
- Завжди комітьте `.meta` файли разом з ассетами.
- Не редагуйте одну й ту саму сцену одночасно. Ділиться на окремі сцени й префаби та домовляйтесь, хто що чіпає.
- Перед роботою: `git pull`. Після: `git add .` → `git commit -m "..."` → `git push`.

## Моделі з Meshy

- Для Unity експортуйте **FBX** (анімовані/заріґовані персонажі завжди FBX). GLB працює тільки з пакетом glTFast.
- Кладіть моделі в `Assets/Models/<назва>/`.
- FBX/GLB, текстури, звуки та відео автоматично йдуть через **Git LFS** (див. `.gitattributes`).
- Сирі варіанти з Meshy, які ще перебираєте, не комітьте: кожна версія файлу займає місце в LFS-ліміті (10 ГБ сховища і 10 ГБ завантажень на місяць на акаунт власника). Для чернеток є ігнорована папка `MeshyRaw/` у корені.
- API-ключ Meshy не комітьте. Перед першим комітом після встановлення плагіна перевірте `git status`.
