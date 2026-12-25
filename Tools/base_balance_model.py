"""Модель баланса базы (Survival life).

Читает ассеты из Assets/_Project/Data (постройки, выжившие, ночи, рейдеры, торговец, вылазки) и печатает:
- производство еды / воды / дерева по уровням построек и сколько выживших это кормит;
- путь до Мастерской 4: что нужно и что приходит за первые 6 рейдов (~2 реальных дня);
- силу ночной орды по стадиям лагеря против огня обороны;
- налёт рейдеров против огня лагеря.

Лут рейдов берётся из модели напарника (Tools/balance_model.py). Цели и допущения — Docs/02_Design/Balance.md.
Запуск из корня репо: python3 Tools/base_balance_model.py   (нужен только Python 3).
"""
import glob
import io
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
if hasattr(sys.stdout, 'buffer'):
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')
import balance_model as RAID  # noqa: E402  (лут рейдов)

ROOT = os.path.join(HERE, '..', 'Assets', '_Project', 'Data')

# ---------- допущения ----------
SESSIONS_PER_DAY = 3      # заходов в игру за реальные сутки (утро, день, вечер)
GAP_HOURS = 8             # между заходами; за заход забираешь то, что накопилось (не больше буфера)
AVG_STAT = 3              # средний стат выжившего (1–5)
MEALS_PER_DAY = 24 / 8    # приём пищи раз в mealIntervalHours (реальные часы) — подставится из ассета
RAIDS = ['Farm', 'Farm', 'Junkyard', 'Junkyard', 'MeatPlant', 'MeatPlant']  # первые 6 рейдов
DAYS = 2                  # за сколько реальных суток эти 6 рейдов
EXPEDITIONS_PER_DAY = 4   # вылазок на Свалку в сутки (2 места, ~4 ч, не каждый раз успеваешь отправить)

# ---------- мини-парсер Unity YAML (вложенные списки/словари) ----------
GUID = {}
for meta in glob.glob(ROOT + '/**/*.asset.meta', recursive=True):
    GUID[re.search(r'guid: (\w+)', open(meta).read()).group(1)] = os.path.basename(meta)[:-11]
ITEM_ID = {}
for p in glob.glob(ROOT + '/Items/*.asset'):
    m = re.search(r'^  id: (\S+)', open(p, encoding='utf-8').read(), re.M)
    if m:
        ITEM_ID[os.path.basename(p)[:-6]] = m.group(1)


def _scalar(v):
    v = v.strip()
    if v.startswith('{') and v.endswith('}'):
        g = re.search(r'guid: (\w+)', v)
        if g:
            name = GUID.get(g.group(1), '?')
            return ITEM_ID.get(name, name)
        return {k: _scalar(x) for k, x in re.findall(r'(\w+):\s*([^,}]*)', v)}
    if v == '[]':
        return []
    for cast in (int, float):
        try:
            return cast(v)
        except ValueError:
            pass
    return v


def load(name):
    path = glob.glob(ROOT + '/**/' + name + '.asset', recursive=True)[0]
    toks = [line.rstrip('\n') for line in open(path, encoding='utf-8')
            if line.strip() and not line.startswith(('%', '---'))]

    def block(i, ind):
        if toks[i].lstrip().startswith('- '):
            out = []
            while i < len(toks):
                line = toks[i]
                cur = len(line) - len(line.lstrip(' '))
                if cur != ind or not line.lstrip().startswith('- '):
                    break
                body = line.lstrip()[2:]
                if re.match(r'^\w+:', body):
                    toks[i] = ' ' * (ind + 2) + body
                    val, i = block(i, ind + 2)
                    out.append(val)
                else:
                    out.append(_scalar(body))
                    i += 1
            return out, i
        out = {}
        while i < len(toks):
            line = toks[i]
            cur = len(line) - len(line.lstrip(' '))
            if cur < ind or line.lstrip().startswith('- ') and cur == ind:
                break
            if cur > ind:
                i += 1
                continue
            m = re.match(r'^\s*(\w+):\s?(.*)$', line)
            i += 1
            if not m:
                continue
            key, val = m.groups()
            if val.strip() == '' and i < len(toks):
                nxt = toks[i]
                nind = len(nxt) - len(nxt.lstrip(' '))
                if nind > ind or (nind == ind and nxt.lstrip().startswith('- ')):
                    out[key], i = block(i, nind)
                    continue
            out[key] = _scalar(val) if val.strip() else None
        return out, i

    data, _ = block(0, 0)
    return data.get('MonoBehaviour', data)


def cost(level):
    return {c['item']: c['count'] for c in (level.get('cost') or [])}


def add(total, part, k=1.0):
    for key, val in part.items():
        total[key] = total.get(key, 0) + val * k


B = {os.path.basename(p)[2:-6]: load(os.path.basename(p)[:-6]) for p in glob.glob(ROOT + '/Buildings/B_*.asset')}
SURV = load('SurvivorSettings')
MEALS_PER_DAY = 24 / float(SURV['mealIntervalHours'])
WORKER = float(SURV['workBonusBase']) + float(SURV['workBonusPerStat']) * AVG_STAT


def per_day(rate, buffer):
    """Сколько реально забираешь за сутки при SESSIONS_PER_DAY заходах."""
    return SESSIONS_PER_DAY * min(rate * GAP_HOURS, buffer)


def production_report():
    print('Производство (реальные часы; работник со статом %d даёт +%d%%; %d захода в сутки по %d ч):'
          % (AVG_STAT, WORKER * 100, SESSIONS_PER_DAY, GAP_HOURS))
    print('  %-10s %-4s %-7s %-6s %-8s %-16s %s' % ('', 'ур.', 'в час', 'буфер', 'рабочих', 'в сутки (полный)', 'кормит'))
    for bid in ('Garden', 'Well', 'Woodpile'):
        if bid not in B:
            continue
        for n, lv in enumerate(B[bid]['levels'], 1):
            rate = float(lv['producedPerHour'])
            slots = int(lv['survivorSlots'])
            full = rate * (1 + WORKER * slots)
            got = per_day(full, int(lv['productionCapacity']))
            feeds = '%.1f' % (got / MEALS_PER_DAY) if bid != 'Woodpile' else '—'
            print('  %-10s %-4d %-7.2f %-6d %-8d %-16.0f %s' % (bid, n, rate, int(lv['productionCapacity']), slots, got, feeds))
    print('  Один выживший съедает %.0f еды и %.0f воды в сутки; в лагере до 14 (Дом 6 + 4 палатки по 2).'
          % (MEALS_PER_DAY * float(SURV['foodPerMeal']), MEALS_PER_DAY * float(SURV['waterPerMeal'])))


# ---------- путь до Мастерской 4 ----------
def raid_income(loc):
    if loc == 'Farm':
        e = RAID.expect('LT_Crate')
        out = {}
        add(out, e, 8)
        add(out, RAID.expect('LT_Zombie'), 20)
        return out
    lt, crates, zs, boss, mix = RAID.LOCATIONS[loc]
    out = {}
    add(out, RAID.expect(lt), crates)
    add(out, RAID.expect(RAID.BOSS_LOOT[boss]))
    add(out, RAID.expect('LT_Zombie'), RAID.KILLS)
    return out


NAMES = {'Wood': 'wood', 'Metal': 'metal', 'Parts': 'parts', 'Cloth': 'cloth', 'Fuel': 'fuel', 'FoodCan': 'food_can',
         'Water': 'water'}


def path_report():
    need = {}
    path = [('House', [2]), ('Workshop', [1, 2, 3, 4]), ('Garden', [1]), ('Well', [1]), ('Woodpile', [1]),
            ('Tent', [1]), ('Turret', [1])]
    minutes = 0
    for bid, levels in path:
        if bid not in B:
            continue
        for lv in levels:
            level = B[bid]['levels'][lv - 1]
            add(need, cost(level))
            if bid == 'Workshop':
                minutes += float(level['buildTimeSeconds']) / 60
    add(need, cost(B['Wall']['levels'][0]), 4)          # 4 секции частокола
    add(need, {'metal': 3, 'parts': 1}, 6)               # 6 крафтов патронов 9 мм (~35% нехватки на ранних рейдах)

    income = {}
    for loc in RAIDS:
        add(income, {NAMES[k]: v for k, v in raid_income(loc).items() if k in NAMES})
    exp = {NAMES[k]: v for k, v in RAID.expect('LT_Exp_junkyard').items() if k in NAMES}
    add(income, exp, EXPEDITIONS_PER_DAY * (DAYS - 0.5))   # Свалка открыта к середине первых суток
    if 'Woodpile' in B:
        lv = B['Woodpile']['levels'][0]
        add(income, {'wood': per_day(float(lv['producedPerHour']) * (1 + WORKER), int(lv['productionCapacity']))},
            DAYS - 0.5)
    quests = {}
    for p in glob.glob(ROOT + '/Quests/Q_Act1*.asset') + glob.glob(ROOT + '/Quests/Q_Tutorial*.asset'):
        for r in load(os.path.basename(p)[:-6]).get('rewards') or []:
            add(quests, {r['item']: r['count']})
    add(income, quests)

    print('\nПуть до Мастерской 4 за первые %d рейдов (%s), ~%d сут.:' % (len(RAIDS), ', '.join(RAIDS), DAYS))
    print('  Нужно: Дом 2, Мастерская 1–4 (стройка %.0f мин), огород, колодец, дровяник, палатка, турель,'
          ' 4 частокола, 6 крафтов патронов' % minutes)
    print('  %-8s %-8s %-8s %s' % ('', 'нужно', 'приходит', 'запас'))
    for res in ('wood', 'metal', 'parts', 'cloth', 'fuel'):
        n, g = need.get(res, 0), income.get(res, 0)
        print('  %-8s %-8.0f %-8.0f %+.0f' % (res, n, g, g - n))
    print('  Приход: рейды + вылазки на Свалку (%d в сутки) + дровяник 1 ур. + награды акта 1.' % EXPEDITIONS_PER_DAY)


# ---------- ночи ----------
def night_report():
    s = load('NightAttackSettings')
    cls = open(os.path.join(HERE, '..', 'Assets', '_Project', 'Scripts', 'Camp', 'NightAttackSettings.cs'),
               encoding='utf-8').read()

    def setting(name):
        if name in s:
            return float(s[name])
        return float(re.search(r'public (?:float|int) %s = ([\d.]+)f?;' % name, cls).group(1))

    base, per_s, per_l = setting('baseStrength'), setting('strengthPerSurvivor'), setting('strengthPerBuildingLevel')
    turret = B['Turret']['levels'][0]
    t_power = int(turret['defensePower'])
    guard_gear = {g['item']: int(g['guardPower']) for g in SURV['gear']}
    stages = [
        # стадия, выживших, уровней построек (без обороны), охранников, оружие охраны, турелей
        ('начало', 2, 4, 1, 'pistol', 0),
        ('~3 рейд', 4, 8, 1, 'pistol', 0),
        ('~6 рейд', 6, 13, 2, 'pistol', 1),
        ('середина', 9, 20, 3, 'shotgun', 2),
        ('поздно', 12, 26, 4, 'rifle', 3),
        ('всё построено', 14, 31, 4, 'assault_rifle', 4),
        ('+4 турели', 14, 31, 4, 'assault_rifle', 8),
    ]
    free, share = int(setting('freeTurrets')), setting('extraTurretShare')
    per_up = setting('strengthPerTurretUpgrade')
    print('\nНочная орда: %.0f + %.0f × выжившие + %.0f × уровни построек (без обороны); осень ×1.15, эфир до +50%%'
          % (base, per_s, per_l))
    print('  %-14s %-8s %-7s %-6s %-26s %s' % ('стадия', 'выживш.', 'уровни', 'сила', 'огонь (охрана + турели)', 'итог'))
    for name, n, lv, guards, gun, turrets in stages:
        strength = base + per_s * n + per_l * lv + share * t_power * max(0, turrets - free)
        fire = guards * (2 * AVG_STAT + guard_gear.get(gun, 0)) + turrets * t_power
        verdict = 'отбились' if fire >= strength else 'перелёт %d — держит частокол' % (strength - fire)
        print('  %-14s %-8d %-7d %-6.0f %-26s %s' % (name, n, lv, strength,
                                                    '%d (%d×%s + %d тур.)' % (fire, guards, gun, turrets), verdict))
    # Лишняя турель (сверх freeTurrets): её огонь против того, на сколько усилилась орда — обычной ночью и в худшую
    print('  Турель сверх %d: огонь / на сколько сильнее орда (обычная ночь; осень + эфир + разброс)' % free)
    kinds = [('ур. 1', B['Turret']['levels'][0], 1), ('ур. 2', B['Turret']['levels'][1], 2)]
    kinds += [(b['id'], b['levels'][0], 3) for b in B['Turret']['branches']]
    for name, level, lv in kinds:
        fire = int(level['defensePower'])
        grow = per_up * (lv - 1) + share * fire
        print('    %-13s %-3d / %.1f; %.1f' % (name, fire, grow, grow * 1.15 * 1.5 * 1.15))
    print('  Частокол 1 ур. держит %d урона (×10 за единицу перелёта): 4 секции гасят перелёт до ~%d.'
          % (int(B['Wall']['levels'][0]['defenseHealth']), 4 * int(B['Wall']['levels'][0]['defenseHealth']) / 10))


# ---------- рейдеры ----------
def raider_report():
    r = load('RaiderSettings')
    base, per = float(r['raidBaseStrength']), float(r['raidStrengthPerThreat'])
    print('\nНалёт рейдеров: %.0f + %.1f × угроза; огонь = охрана + остальные ×%.1f + турели'
          % (base, per, float(r['nonGuardFireFactor'])))
    for threat in (40, 60, 80, 100):
        print('  угроза %-4d сила %.0f' % (threat, base + per * threat))
    print('  Угроза растёт на %.0f/ч (богатый склад +%.0f/ч, эфир +%.0f/ч): гонец (%.0f) через ~%.0f ч игры.'
          % (float(r['threatPerHour']), float(r['wealthThreatPerHour']), float(r['broadcastThreatPerHour']),
             float(r['envoyThreshold']), float(r['envoyThreshold']) / float(r['threatPerHour'])))


if __name__ == '__main__':
    production_report()
    path_report()
    night_report()
    raider_report()
