import { describe, expect, it } from 'vitest';
import {
  breakdownChecks,
  cooldownDetail,
  fightPercent,
  formatAmount,
  formatClock,
  itemQualityName,
  logEdition,
  wowheadBase,
  wowheadItemUrl,
  wowheadSpellUrl
} from './breakdownUtils';
import { breakdownFixture } from './testing/breakdownFixture';

describe('breakdown formatting', () => {
  it.each([
    [0, '0:00'],
    [59.6, '1:00'],
    [722.3, '12:02'],
    [-5, '0:00'],
    [Number.NaN, '0:00']
  ])('formats %s seconds as %s', (seconds, text) => expect(formatClock(seconds)).toBe(text));

  it.each([
    [455.4, '455'],
    [9999, '9,999'],
    [12_345, '12.3k'],
    [1_234_567, '1.23M'],
    [Number.POSITIVE_INFINITY, '0']
  ])('shortens %s to %s', (value, text) => expect(formatAmount(value)).toBe(text));

  it('positions times on the fight and clamps them to the track', () => {
    expect(fightPercent(30, 120)).toBe(25);
    expect(fightPercent(-1, 120)).toBe(0);
    expect(fightPercent(200, 120)).toBe(100);
    expect(fightPercent(5, 0)).toBe(0);
  });

  it('names item qualities, defaulting to common', () => {
    expect(itemQualityName(4)).toBe('epic');
    expect(itemQualityName(42)).toBe('common');
  });
});

describe('Wowhead links', () => {
  it.each([
    ['forever', 'era', 'forever'],
    ['Forever', 'retail', 'forever'],
    ['The War Within', 'forever', 'retail'],
    ['mists', 'era', 'mop'],
    ['tbc', 'era', 'anniversary'],
    ['classic_sod', 'era', 'classic_sod'],
    ['classic', 'forever', 'era'],
    [null, 'forever', 'forever'],
    ['unknown', 'mop', 'mop']
  ])('a log recorded in %s, with %s selected, is %s', (expansion, selected, edition) =>
    expect(logEdition(expansion, selected)).toBe(edition)
  );

  it.each([
    ['retail', 'https://www.wowhead.com/'],
    ['Forever', 'https://www.wowhead.com/forever/'],
    ['anniversary', 'https://www.wowhead.com/tbc/'],
    ['mop', 'https://www.wowhead.com/mop-classic/'],
    ['unknown', 'https://www.wowhead.com/classic/']
  ])('uses the right site section for %s', (edition, base) =>
    expect(wowheadBase(edition)).toBe(base)
  );

  it('links items with their enchant and gems so the tooltip shows them', () => {
    const [head, shoulder, mainHand] = breakdownFixture().character!.gear;
    expect(wowheadItemUrl('retail', head)).toBe('https://www.wowhead.com/item=252605?ench=2543');
    expect(wowheadItemUrl('retail', shoulder)).toBe('https://www.wowhead.com/item=13116');
    expect(wowheadItemUrl('era', mainHand)).toBe(
      'https://www.wowhead.com/classic/item=279910?ench=1900&gems=5'
    );
    expect(wowheadSpellUrl('retail', 3045)).toBe('https://www.wowhead.com/spell=3045');
  });
});

describe('cooldown detail', () => {
  it('counts possible uses only when the game data gives a cooldown', () => {
    const [rapidFire, restoreMana] = breakdownFixture().cooldowns;
    expect(cooldownDetail(rapidFire)).toBe(
      'Cooldown · 2 uses of 3 possible · 5:00 cooldown · shortest gap 1:10'
    );
    expect(cooldownDetail({ ...rapidFire, cooldownSeconds: null, possibleUses: null })).toBe(
      'Cooldown · 2 uses · shortest gap 1:10'
    );
    expect(cooldownDetail(restoreMana)).toBe('Consumable · 1 use');
  });

  it('gives movement abilities no possible-uses warning', () => {
    const [rapidFire] = breakdownFixture().cooldowns;
    const cheetah = {
      ...rapidFire,
      ability: 'Aspect of the Cheetah',
      category: 'Movement' as const,
      cooldownSeconds: null,
      possibleUses: null
    };
    const checks = breakdownChecks(breakdownFixture({ cooldowns: [cheetah] }));
    expect(checks.map((check) => check.text).join()).not.toContain('Aspect of the Cheetah');
  });
});

describe('breakdown checks', () => {
  it('lists missing enchants and consumables, unused cooldown uses, waste, mana and activity', () => {
    expect(breakdownChecks(breakdownFixture())).toEqual([
      { tone: 'warn', text: 'Missing enchant: Shoulder' },
      { tone: 'warn', text: 'No food buff at the pull' },
      { tone: 'warn', text: 'Rapid Fire: 2 of 3 possible uses' },
      { tone: 'info', text: '120 mana wasted by overcapping' },
      { tone: 'info', text: 'Ended the fight with 10% mana' },
      { tone: 'info', text: 'Casting about 59% of the fight (estimate)' }
    ]);
  });

  it('flags unused retail potions only when the possible count is known', () => {
    const consumables = { ...breakdownFixture().consumables, missing: [] };
    const potions = (used: number, possible: number | null) =>
      breakdownChecks(
        breakdownFixture({
          character: null,
          consumables: { ...consumables, potionsUsed: used, potionsPossible: possible }
        })
      )
        .map((check) => check.text)
        .filter((text) => text.startsWith('Potions'));
    expect(potions(1, 2)).toEqual(['Potions: 1 of 2 possible']);
    expect(potions(2, 2)).toEqual([]);
    expect(potions(0, null)).toEqual([]);
  });

  it('stays quiet when nothing stands out', () => {
    const quiet = breakdownFixture({
      character: null,
      consumables: {
        prepull: [],
        inFight: [],
        weaponEnhancements: [],
        missing: [],
        potionsUsed: 0,
        potionsPossible: null
      },
      cooldowns: [{ ...breakdownFixture().cooldowns[0], possibleUses: 2 }],
      resources: [{ ...breakdownFixture().resources[0], type: 3, wasted: 0 }],
      activity: { casts: 0, castsPerMinute: 0, activeTimePercent: 0, downtimeSeconds: 0 }
    });
    expect(breakdownChecks(quiet)).toEqual([]);
  });
});
