import type { PlayerBreakdown } from '../models/PlayerBreakdown';

/** A small Hunter breakdown over a 120 second fight, shaped like the API's response. */
export function breakdownFixture(overrides: Partial<PlayerBreakdown> = {}): PlayerBreakdown {
  return {
    character: {
      expansion: 'forever',
      averageItemLevel: 61.2,
      gear: [
        {
          slot: 0,
          slotName: 'Head',
          itemId: 252605,
          itemLevel: 61,
          quality: 4,
          icon: 'inv_helmet_09.jpg',
          permanentEnchant: 2543,
          temporaryEnchant: null,
          gems: [],
          enchantable: true,
          missingEnchant: false
        },
        {
          slot: 2,
          slotName: 'Shoulder',
          itemId: 13116,
          itemLevel: 61,
          quality: 3,
          icon: 'inv_shoulder_18.jpg',
          permanentEnchant: null,
          temporaryEnchant: null,
          gems: [],
          enchantable: true,
          missingEnchant: true
        },
        {
          slot: 15,
          slotName: 'Main hand',
          itemId: 279910,
          name: 'Ironfoe',
          itemLevel: 62,
          quality: 2,
          icon: 'bad icon/!',
          permanentEnchant: 1900,
          temporaryEnchant: 2629,
          permanentEnchantName: 'Crusader',
          temporaryEnchantName: 'Brilliant Mana Oil',
          gems: [{ id: 5, itemLevel: 70, icon: null }],
          enchantable: true,
          missingEnchant: false
        },
        {
          slot: 1,
          slotName: 'Neck',
          itemId: 15411,
          itemLevel: 63,
          quality: 5,
          icon: null,
          permanentEnchant: null,
          temporaryEnchant: null,
          gems: [],
          enchantable: false,
          missingEnchant: false
        }
      ],
      missingEnchantSlots: ['Shoulder'],
      stats: [
        { name: 'Agility', value: 541 },
        { name: 'Critical strike', value: 98 }
      ],
      talents: [{ spellId: 415370, name: 'Lone Wolf', icon: 'ability_mount_whitedirewolf.jpg' }],
      raidBuffs: [{ spellId: 6673, name: 'Battle Shout', icon: null }]
    },
    activity: { casts: 30, castsPerMinute: 15, activeTimePercent: 59.1, downtimeSeconds: 49.1 },
    abilities: [
      {
        ability: 'Auto Shot',
        spellIds: [75],
        icon: 'ability_whirlwind.jpg',
        casts: 20,
        castsPerMinute: 10,
        medianGapSeconds: 1.5,
        amount: 30000,
        sharePercent: 60,
        hits: 20,
        critPercent: 22.3,
        averageHit: 1500
      },
      {
        ability: 'Aimed Shot',
        spellIds: [20904],
        icon: null,
        casts: 5,
        castsPerMinute: 2.5,
        medianGapSeconds: null,
        amount: 20000,
        sharePercent: 40,
        hits: 5,
        critPercent: null,
        averageHit: null
      },
      {
        ability: 'Rapid Fire',
        spellIds: [3045],
        icon: 'ability_hunter_runningshot.jpg',
        casts: 2,
        castsPerMinute: 1,
        medianGapSeconds: 70,
        amount: 0,
        sharePercent: 0,
        hits: 0,
        critPercent: null,
        averageHit: null
      },
      {
        ability: 'Volley',
        spellIds: [1279715],
        icon: null,
        casts: 0,
        castsPerMinute: 0,
        medianGapSeconds: null,
        amount: 0,
        sharePercent: 0,
        hits: 0,
        critPercent: null,
        averageHit: null
      }
    ],
    resources: [
      {
        type: 0,
        name: 'Mana',
        max: 4320,
        start: 4320,
        lowest: 0,
        ending: 432,
        spent: 6000,
        gained: 2500,
        wasted: 120,
        samples: [
          { seconds: 1, amount: 4320 },
          { seconds: 1, amount: 4090 },
          { seconds: 60, amount: 432 }
        ],
        spentByAbility: [{ ability: 'Aimed Shot', spellId: 20904, casts: 5, total: 1550 }],
        gainsBySource: [
          { ability: 'Restore Mana', spellId: 17531, count: 1, total: 1800, wasted: 0 },
          { ability: 'Judgement of Wisdom', spellId: 20353, count: 12, total: 820, wasted: 120 }
        ]
      },
      {
        type: 4,
        name: 'Combo Points',
        max: 5,
        start: 0,
        lowest: 0,
        ending: 0,
        spent: 0,
        gained: 0,
        wasted: 0,
        samples: [],
        spentByAbility: [],
        gainsBySource: []
      }
    ],
    cooldowns: [
      {
        ability: 'Rapid Fire',
        spellId: 3045,
        icon: 'ability_hunter_runningshot.jpg',
        category: 'Cooldown',
        useSeconds: [5, 75],
        shortestGapSeconds: 70,
        cooldownSeconds: 300,
        possibleUses: 3,
        nearbyMechanics: []
      },
      {
        ability: 'Restore Mana',
        spellId: 17531,
        icon: null,
        category: 'Consumable',
        useSeconds: [60],
        shortestGapSeconds: null,
        cooldownSeconds: null,
        possibleUses: null,
        nearbyMechanics: []
      }
    ],
    buffs: [
      {
        ability: 'Rapid Fire',
        spellId: 3045,
        icon: 'ability_hunter_runningshot.jpg',
        category: 'Cooldown',
        uptimePercent: 25,
        applications: 2,
        windows: [
          { start: 5, end: 20 },
          { start: 75, end: 90 }
        ]
      },
      {
        ability: 'Quick Shots',
        spellId: 6150,
        icon: null,
        category: 'Proc',
        uptimePercent: 40,
        applications: 6,
        windows: [{ start: 30, end: 78 }]
      },
      {
        ability: 'Power Infusion',
        spellId: 10060,
        icon: null,
        category: 'External',
        uptimePercent: 12.5,
        applications: 1,
        windows: [{ start: 90, end: 105 }]
      },
      {
        ability: 'Elixir of the Mongoose',
        spellId: 17538,
        icon: null,
        category: 'Consumable',
        uptimePercent: 100,
        applications: 1,
        windows: [{ start: 0, end: 120 }]
      }
    ],
    consumables: {
      prepull: [
        {
          ability: 'Elixir of the Mongoose',
          spellId: 17538,
          icon: 'inv_potion_32.jpg',
          category: 'Elixir',
          useSeconds: []
        }
      ],
      inFight: [
        {
          ability: 'Restore Mana',
          spellId: 17531,
          icon: null,
          category: 'Potion',
          item: 'Major Mana Potion',
          useSeconds: [60]
        }
      ],
      weaponEnhancements: [
        {
          slotName: 'Main hand',
          enchantId: 2629,
          name: 'Brilliant Mana Oil',
          icon: 'inv_potion_100.jpg'
        }
      ],
      missing: ['Food buff'],
      potionsUsed: 2,
      potionsPossible: null
    },
    throughput: [
      { startSeconds: 0, amount: 2000, perSecond: 400 },
      { startSeconds: 5, amount: 3000, perSecond: 600 }
    ],
    casts: [
      { seconds: 2, spellId: 75, castSeconds: null },
      { seconds: 5, spellId: 3045, castSeconds: null },
      { seconds: 9, spellId: 20904, castSeconds: 2.5 }
    ],
    ...overrides
  };
}
