"""Модель баланса рейда (Survival life).

Читает ассеты из Assets/_Project/Data и печатает:
- сколько выстрелов нужно на каждого врага и босса (обычные / бронебойные патроны);
- сколько длится чистая стрельба по боссу;
- патроны за рейд по локациям: сколько нужно и сколько находишь;
- фрагменты оружия за рейд.

Запуск из корня репо: python3 Tools/balance_model.py   (нужен только Python 3).
Допущения и цели — Docs/02_Design/Balance.md. Это грубая модель, а не замена тестам в Play.

ВНИМАНИЕ: Tools/base_balance_model.py (база, LoGGerty) импортирует отсюда LOCATIONS, BOSS_LOOT, KILLS и expect() —
не переименовывать и не менять их формат без согласования.
"""
import glob
import math
import os
import re

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', '_Project', 'Data')
HIT = 0.8           # доля попаданий для одиночных пуль
PELLET_HIT = 0.6    # доля дробин, попавших в цель
KILLS = 45          # убийств зомби за рейд (без босса)
# Большие карты (18.12): своё число убийств за рейд. Свалка 210×450 — ~110 зомби по зонам, за рейд ~100 убийств
KILLS_BY_LOC = {'Junkyard': 100, 'MeatPlant': 100, 'Hospital': 100, 'OilDepot': 100, 'TreatmentPlant': 100, 'AmusementPark': 100}

# ---------- чтение ассетов ----------
GUID = {}
for meta in glob.glob(ROOT + '/**/*.asset.meta', recursive=True):
    GUID[re.search(r'guid: (\w+)', open(meta).read()).group(1)] = os.path.basename(meta)[:-11]


def parse(path):
    data, cur = {}, None
    for line in open(path, encoding='utf-8'):
        m = re.match(r'^  (\w+):\s*(.*)$', line)
        if m:
            key, val = m.groups()
            cur = key
            g = re.search(r'guid: (\w+)', val)
            data[key] = GUID.get(g.group(1), '?') if g else ([] if val == '' else val)
            continue
        m = re.match(r'^  [- ] (.*)$', line)
        if m and cur is not None:
            if not isinstance(data[cur], list):
                data[cur] = []
            val = m.group(1)
            g = re.search(r'guid: (\w+)', val)
            data[cur].append(GUID.get(g.group(1), '?') if g else val)
    return data


A = {os.path.basename(p)[:-6]: parse(p) for p in glob.glob(ROOT + '/**/*.asset', recursive=True)}
W = {n[2:]: A[n] for n in A if n.startswith('W_')}
Z = {n[2:]: A[n] for n in A if n.startswith('Z_')}
R = {n[2:]: A[n] for n in A if n.startswith('R_')}

# Жёсткость боссов (Data/Bosses/BD_*): здоровье = maxHealth × health, если галочка enabled стоит
for _z in Z.values():
    _d = A.get(_z.get('bossDifficulty') or '')
    if _d and _d.get('enabled') == '1':
        _z['maxHealth'] = str(float(_z['maxHealth']) * float(_d['health']))


def f(d, key, default):
    v = d.get(key)
    return float(v) if v not in (None, '', []) else default


# ---------- бой ----------
def per_bullet(w, e, ap=False, zombie=True):
    """Средний урон одного выстрела (все дробины) с учётом хедшотов, ног и брони."""
    dmg = f(w, 'damage', 0) * (1.1 if ap else 1)
    hs = f(w, 'headshotChance', 0)
    ls = f(w, 'legshotChance', 0) * (1 - hs)
    hb = f(e, 'headshotBonus', 1) if zombie else 1
    lb = f(e, 'legshotBonus', 1) if zombie else 1
    mult = hs * f(w, 'headshotMultiplier', 2) * hb + ls * 0.8 * lb + (1 - hs - ls)
    armor = 0 if ap else f(e, 'armor', 0)
    return dmg * mult * (1 - armor) * max(1, int(f(w, 'pelletsPerShot', 1)))


def shots_exact(w, e, ap=False, zombie=True):
    hit = PELLET_HIT if int(f(w, 'pelletsPerShot', 1)) > 1 else HIT
    return f(e, 'maxHealth', 100) / (per_bullet(w, e, ap, zombie) * hit)


def sustained_rate(w):
    """Выстрелов в секунду с учётом перезарядки."""
    rate, mag, rel = f(w, 'fireRate', 1), f(w, 'magazineSize', 1), f(w, 'reloadTime', 1)
    return rate * mag / (mag + rate * rel)


def kill(w, e, ap=False, zombie=True):
    s = shots_exact(w, e, ap, zombie)
    return math.ceil(s), s / sustained_rate(w)


# ---------- лут ----------
def table(name):
    d = A[name]
    e = d['entries']
    ents = []
    for i in range(0, len(e), 4):
        num = lambda s: float(s.split(': ')[1])
        ents.append((e[i][2:], num(e[i + 1]), num(e[i + 2]), num(e[i + 3])))
    return float(d['minRolls']), float(d['maxRolls']), ents


def expect(name):
    lo, hi, ents = table(name)
    rolls = (lo + hi) / 2
    total = sum(x[3] for x in ents)
    return {it: rolls * w / total * (mn + mx) / 2 for it, mn, mx, w in ents}


POOL = {'AmmoPistol': '9mm', 'AmmoPistolAp': '9mm', 'AmmoShotgun': '12ga', 'AmmoShotgunInc': '12ga',
        'AmmoRifle': '7.62', 'AmmoRifleAp': '7.62', 'AmmoRifleInc': '7.62'}
WPOOL = {'Pistol': '9mm', 'UziDual': '9mm', 'Shotgun': '12ga', 'Rifle': '7.62', 'AssaultRifle': '7.62'}

# локация: таблица ящиков, ящиков на карте, зомби (вес спавна), босс, чем стреляет игрок на этом этапе
LOCATIONS = {
    'Junkyard': ('LT_Junkyard', 55, {'Walker': 5, 'Brute': 1}, 'BossBrute', {'Pistol': .7, 'Shotgun': .3}),  # 210×450: ~55 ящиков + тайник
    'MeatPlant': ('LT_MeatPlant', 55, {'Walker': 5, 'Brute': 1, 'Runner': 2.5}, 'BossButcher', {'Shotgun': .5, 'Pistol': .5}),
    'Hospital': ('LT_Hospital', 70, {'Walker': 5, 'Runner': 2.5, 'Police': 1.5}, 'BossScreamer',
                 {'Rifle': .4, 'Shotgun': .3, 'Pistol': .3}),
    'OilDepot': ('LT_OilDepot', 42, {'Walker': 5, 'Charred': 1, 'Armored': .8}, 'BossPyro',
                 {'Rifle': .4, 'AssaultRifle': .3, 'Shotgun': .3}),
    'TreatmentPlant': ('LT_TreatmentPlant', 29, {'Walker': 5, 'Spitter': 1.5, 'Runner': 2.5}, 'BossMatriarch',
                       {'AssaultRifle': .5, 'Rifle': .3, 'Shotgun': .2}),
    'AmusementPark': ('LT_AmusementPark', 34, {'Walker': 5, 'Runner': 2.5, 'Spitter': 1.5, 'Police': 1.5, 'Brute': 1,
                                               'Armored': .8, 'Charred': 1, 'Animator': 1.2}, 'BossRingmaster',
                      {'AssaultRifle': .5, 'Rifle': .3, 'Shotgun': .2}),
    'Quarry': ('LT_Quarry', 29, {'Walker': 5, 'Runner': 2.5}, 'BossSorvanets', {'AssaultRifle': .4, 'Rifle': .4, 'Shotgun': .2}),
}
BOSS_LOOT = {'BossBrute': 'LT_Boss_Brute', 'BossButcher': 'LT_Boss_Butcher', 'BossScreamer': 'LT_Boss_Screamer',
             'BossPyro': 'LT_Boss_Pyro', 'BossMatriarch': 'LT_Boss_Matriarch', 'BossRingmaster': 'LT_Boss_Ringmaster',
             'BossSorvanets': 'LT_Boss_Sorvanets'}
QUARRY_GUARDS = ['shooter'] * 14 + ['brawler'] * 8 + ['sniper'] * 8  # 210×450: 27 постов, 3 помощника ×1.8 HP
BOSS_EFFECTIVE = {'BossSorvanets': 0.8}  # Сорванец сбегает на 20% HP


# ---------- уровни опасности (Resources/RaidDanger.asset) ----------
def danger_levels():
    """Числа уровней I, II, III и список ценного (имена ассетов предметов)."""
    levels, valuables = [], []
    for line in open(os.path.join(ROOT, '..', 'Resources', 'RaidDanger.asset'), encoding='utf-8'):
        m = re.match(r'^  (- |  )(\w+): ([\d.]+)\s*$', line)
        if m:
            if m.group(1) == '- ':
                levels.append({})
            levels[-1][m.group(2)] = float(m.group(3))
        g = re.match(r'^  - \{fileID: \d+, guid: (\w+)', line)
        if g:
            valuables.append(GUID.get(g.group(1), '?')[2:])
    return levels, valuables


def expect_at(name, level, valuables):
    """expect() на уровне опасности: больше вещей, стопки крупнее, ценное чаще."""
    lo, hi, ents = table(name)
    worth = lambda it: it in valuables or f(A['I_' + it], 'rarity', 0) > 0
    weights = [w * (level['rareWeight'] if worth(it) else 1) for it, _, _, w in ents]
    rolls = (lo + hi) / 2 * level['lootRolls']
    return {it: rolls * w / sum(weights) * (mn + mx) / 2 * (level['lootAmount'] if mx > 1 else 1)
            for (it, mn, mx, _), w in zip(ents, weights)}


def ammo_report(number=1):
    levels, valuables = danger_levels()
    level = levels[number - 1]
    expect = lambda name: expect_at(name, level, valuables)
    tough = lambda e, key: dict(e, maxHealth=str(f(e, 'maxHealth', 100) * level[key]))
    print('\nПатроны за рейд, уровень опасности %d (%d убийств + босс; попадание %d%%, дробь %d%%): нужно / находишь, покрытие'
          % (number, KILLS, HIT * 100, PELLET_HIT * 100))
    for loc, (lt, crates, zs, boss, mix) in LOCATIONS.items():
        kills = (20 if loc == 'Quarry' else KILLS_BY_LOC.get(loc, KILLS)) * level['zombies']
        need = {'9mm': 0.0, '12ga': 0.0, '7.62': 0.0}
        sup = dict(need)
        total_w = sum(zs.values())
        for wn, share in mix.items():
            w = W[wn]
            n = sum(shots_exact(w, tough(Z[z], 'enemyHealth')) * zw / total_w for z, zw in zs.items()) * kills
            n += shots_exact(w, tough(Z[boss], 'bossHealth')) * BOSS_EFFECTIVE.get(boss, 1)
            if loc == 'Quarry':
                n += sum(shots_exact(w, tough(R[r], 'enemyHealth'), zombie=False) for r in QUARRY_GUARDS)
            need[WPOOL[wn]] += n * share
        for it, v in expect(lt).items():
            if it in POOL:
                sup[POOL[it]] += v * crates
        drop = sum(f(Z[z], 'dropChance', .5) * zw / total_w for z, zw in zs.items())
        for it, v in expect('LT_Zombie').items():
            if it in POOL:
                sup[POOL[it]] += v * drop * kills
        for it, v in expect(BOSS_LOOT[boss]).items():
            if it in POOL:
                sup[POOL[it]] += v
        if loc == 'Quarry':
            for it, v in expect('LT_Raider').items():
                if it in POOL:
                    sup[POOL[it]] += v * 0.85 * len(QUARRY_GUARDS)
        cover = sum(min(sup[p], need[p]) for p in need) / sum(need.values())
        cells = '  '.join('%s %3.0f/%3.0f' % (p, need[p], sup[p]) for p in need)
        print('  %-14s %s   покрытие %3.0f%%' % (loc, cells, cover * 100))


def fragments_report():
    print('\nФрагменты за рейд (ящики + босс; в карьере ещё рейдеры): винтовка / автомат')
    for loc, (lt, crates, zs, boss, mix) in LOCATIONS.items():
        e, be = expect(lt), expect(BOSS_LOOT[boss])
        extra = expect('LT_Raider') if loc == 'Quarry' else {}
        tot = [e.get(fr, 0) * crates + be.get(fr, 0) + extra.get(fr, 0) * 0.85 * len(QUARRY_GUARDS)
               for fr in ('RifleFragment', 'AssaultRifleFragment')]
        print('  %-14s %.2f / %.2f' % (loc, tot[0], tot[1]))


def combat_report():
    guns = ['Pistol', 'Shotgun', 'Rifle', 'AssaultRifle']
    print('Выстрелов до убийства (обычные / бронебойные):')
    print('  %-14s' % '' + ''.join('%-14s' % g for g in guns))
    for z in ['Walker', 'Runner', 'Spitter', 'Police', 'Charred', 'Animator', 'Armored', 'Brute', 'Larva']:
        print('  %-14s' % z + ''.join('%-14s' % ('%d / %d' % (kill(W[g], Z[z])[0], kill(W[g], Z[z], True)[0])) for g in guns))
    for r in ['shooter', 'brawler', 'sniper']:
        print('  %-14s' % ('raider_' + r) + ''.join('%-14s' % kill(W[g], R[r], zombie=False)[0] for g in guns))
    print('\nБоссы: выстрелов / секунд чистой стрельбы (реальный бой в 2–3 раза дольше)')
    for b in BOSS_LOOT:
        k = BOSS_EFFECTIVE.get(b, 1)
        cells = ''.join('%-14s' % ('%.0f / %.0f с' % (kill(W[g], Z[b])[0] * k, kill(W[g], Z[b])[1] * k)) for g in guns)
        print('  %-14s' % (b[4:] + ' %.0f' % f(Z[b], 'maxHealth', 0)) + cells)


if __name__ == '__main__':
    combat_report()
    for danger in (1, 2, 3):
        ammo_report(danger)
    fragments_report()
