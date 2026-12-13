import { expect, it } from 'vitest';
import type { RaidAuditRow, RaidMechanics } from './models/PlayerBreakdown';
import { deathCutoff, playerReviews, preparationChecks, raidEvents } from './raidReview';

const mechanics: RaidMechanics = {
  rules: [
    {
      kind: 'avoidable',
      ability: 'Rain of Fire',
      role: null,
      tip: null,
      hits: [
        { seconds: 20, player: 'Mage', className: 'Mage', amount: 1500 },
        { seconds: 100, player: 'Priest', className: 'Priest', amount: 2000 }
      ]
    },
    {
      kind: 'soak',
      ability: 'Hurtful Strike',
      role: null,
      tip: null,
      hits: [{ seconds: 10, player: 'Warrior', className: 'Warrior', amount: 5000 }]
    }
  ],
  deaths: [
    { seconds: 60, player: 'Priest', className: 'Priest', killingAbility: 'Rain of Fire' },
    { seconds: 90, player: 'Mage', className: null, killingAbility: null }
  ],
  consumables: [
    { seconds: 5, player: 'Mage', className: 'Mage', ability: 'Haste', kind: 'Potion' },
    {
      seconds: 70,
      player: 'Priest',
      className: 'Priest',
      ability: 'Healthstone',
      kind: 'Healthstone'
    }
  ],
  tanks: ['Warrior']
};

const row = (overrides: Partial<RaidAuditRow>): RaidAuditRow => ({
  sourceId: 1,
  name: 'Warrior',
  className: 'Warrior',
  averageItemLevel: 100,
  missingEnchantSlots: [],
  missingWeaponEnhancements: null,
  emptySocketSlots: null,
  flasks: ['Flask'],
  elixirs: [],
  food: ['Well Fed'],
  scrolls: [],
  runes: [],
  raidBuffs: 3,
  ...overrides
});

it('cuts off at the chosen death', () => {
  expect(deathCutoff(mechanics, 0)).toBe(Infinity);
  expect(deathCutoff(mechanics, 2)).toBe(90);
  expect(deathCutoff(mechanics, 5)).toBe(Infinity);
});

it('lists every event in time order up to the cutoff', () => {
  expect(raidEvents(mechanics).map((event) => [event.seconds, event.category, event.text])).toEqual(
    [
      [5, 'potion', 'used Haste'],
      [10, 'soak', 'soaked Hurtful Strike (5,000)'],
      [20, 'avoidable', 'hit by Rain of Fire (1,500)'],
      [60, 'death', 'died to Rain of Fire'],
      [70, 'healthstone', 'used Healthstone'],
      [90, 'death', 'died'],
      [100, 'avoidable', 'hit by Rain of Fire (2,000)']
    ]
  );
  expect(raidEvents(mechanics, 60)).toHaveLength(4);
});

it('checks only what the edition has', () => {
  expect(preparationChecks(row({}))).toEqual([
    { label: 'Enchants', ok: true },
    { label: 'Flask or elixirs', ok: true },
    { label: 'Food', ok: true }
  ]);
  expect(
    preparationChecks(
      row({
        missingEnchantSlots: ['Chest'],
        missingWeaponEnhancements: ['Main hand'],
        emptySocketSlots: ['Head'],
        flasks: [],
        food: []
      })
    ).map((check) => [check.label, check.ok])
  ).toEqual([
    ['Enchants missing: Chest', false],
    ['Oil or stone missing: Main hand', false],
    ['Empty sockets: Head', false],
    ['No flask or elixirs', false],
    ['No food buff', false]
  ]);
  expect(
    preparationChecks(row({ missingWeaponEnhancements: [], emptySocketSlots: [] })).map(
      (check) => check.label
    )
  ).toEqual(['Enchants', 'Oil or stone', 'Gems', 'Flask or elixirs', 'Food']);
});

it('scores each player, lowest first', () => {
  const reviews = playerReviews(mechanics, [
    row({}),
    row({ sourceId: 2, name: 'Mage', className: 'Mage', food: [] })
  ]);
  expect(
    reviews.map((review) => [review.player, review.score, review.mechanics, review.preparation])
  ).toEqual([
    ['Priest', 65, 65, null],
    ['Mage', 66, 65, 67],
    ['Warrior', 100, 100, 100]
  ]);
  const warrior = reviews.find((review) => review.player === 'Warrior')!;
  expect([warrior.tank, warrior.soaks]).toEqual([true, 1]);
  const mage = reviews.find((review) => review.player === 'Mage')!;
  expect([mage.potions, mage.avoidableHits, mage.avoidableDamage, mage.deaths.length]).toEqual([
    1, 1, 1500, 1
  ]);
  const early = playerReviews(mechanics, [], 30);
  expect(early.map((review) => review.player)).toEqual(['Mage', 'Warrior']);
  expect(early[0]).toMatchObject({ deaths: [], potions: 1, avoidableHits: 1, score: 95 });
});

it('drops to zero rather than below', () => {
  const many: RaidMechanics = {
    ...mechanics,
    deaths: [],
    rules: [
      {
        kind: 'avoidable',
        ability: 'Fire',
        role: null,
        tip: null,
        hits: Array.from({ length: 25 }, (_, index) => ({
          seconds: index,
          player: 'Rogue',
          className: null,
          amount: 1
        }))
      }
    ],
    consumables: []
  };
  expect(playerReviews(many, [])[0]).toMatchObject({ player: 'Rogue', mechanics: 0, score: 0 });
});
