import { describe, expect, it } from 'vitest';
import {
  getApiEditionSlug,
  getAllowedClassIds,
  getAvailableClassesForVersion,
  getAvailableSpecsForVersion,
  getDefaultDifficultyId,
  getDifficultyOptions,
  getEditionIconUrl,
  getEditionOptions,
  getEditionSlug,
  getRaidBossOptions,
  getRaidsForEdition,
  groupRaidsByPhase
} from './raidCatalog';
import type { RaidCatalog } from './models/RaidCatalog';
import { TEST_EDITIONS } from './testing/editionFixtures';

const sampleCatalog: RaidCatalog = {
  editions: TEST_EDITIONS,
  instances: {
    retail: [
      {
        zoneId: 38,
        slug: 'the-raid',
        name: 'The Raid',
        edition: 'retail',
        phase: 2,
        bosses: [
          { name: 'Boss One', slug: '', mapped: false },
          { name: 'Boss Two', slug: '', mapped: false }
        ],
        isAvailable: true
      },
      {
        zoneId: 39,
        slug: 'azuregos',
        name: 'Azuregos',
        edition: 'retail',
        phase: 0,
        bosses: [{ name: 'Azuregos', slug: '', mapped: false }],
        isAvailable: true
      }
    ],
    anniversary: [
      {
        zoneId: 1008,
        slug: 'gruulslair',
        name: "Gruul's Lair",
        edition: 'anniversary',
        phase: 1,
        bosses: [{ name: 'High King Maulgar', slug: '', mapped: false }],
        isAvailable: true
      }
    ],
    classic: [
      {
        zoneId: 40,
        slug: 'molten-core',
        name: 'Molten Core',
        edition: 'classic',
        phase: 1,
        bosses: [{ name: 'Lucifron', slug: '', mapped: false }],
        isAvailable: true
      }
    ]
  }
};

describe('raid catalog version mapping', () => {
  it('maps Retail to the retail edition slug', () => {
    expect(getEditionSlug(sampleCatalog, 'Retail')).toBe('retail');
    expect(getEditionSlug(sampleCatalog, 'Anniversary')).toBe('anniversary');
    expect(getEditionSlug(sampleCatalog, 'Unknown')).toBe('');
  });

  it('maps API editions separately for Anniversary and Era', () => {
    expect(getApiEditionSlug(sampleCatalog, 'Anniversary')).toBe('anniversary');
    expect(getApiEditionSlug(sampleCatalog, 'Era')).toBe('era');
    expect(getApiEditionSlug(sampleCatalog, 'Retail')).toBe('retail');
    expect(getApiEditionSlug(sampleCatalog, 'Season of Discovery')).toBe('classic_sod');
    expect(getApiEditionSlug(sampleCatalog, 'Forever')).toBe('forever');
    expect(getEditionSlug(sampleCatalog, 'Forever')).toBe('forever');
    expect(getApiEditionSlug(sampleCatalog, 'Unknown')).toBe('');
  });

  it('maps Season of Discovery to its catalog and icon', () => {
    expect(getEditionSlug(sampleCatalog, 'Season of Discovery')).toBe('classic_sod');
    expect(getEditionIconUrl(sampleCatalog, 'Season of Discovery')).toBe(
      '/images/wow/editions/sod-classic.png'
    );
    expect(
      getRaidsForEdition(
        {
          ...sampleCatalog,
          instances: {
            ...sampleCatalog.instances,
            classic_sod: [
              {
                zoneId: 2007,
                slug: 'blackfathomdeeps',
                name: 'Blackfathom Deeps',
                edition: 'classic_sod',
                phase: 1,
                bosses: [],
                isAvailable: true
              }
            ]
          }
        },
        'Season of Discovery'
      )
    ).toHaveLength(1);
    expect(getAllowedClassIds(sampleCatalog, 'Season of Discovery')).toEqual([
      1, 2, 3, 4, 5, 7, 8, 9, 11
    ]);
  });

  it('orders edition options by the catalog order', () => {
    const shuffled = { ...sampleCatalog, editions: [...TEST_EDITIONS].reverse() };
    expect(getEditionOptions(shuffled)).toEqual([
      'Forever',
      'Anniversary',
      'Mists of Pandaria',
      'Era',
      'Season of Discovery',
      'Retail'
    ]);
    expect(getEditionOptions(null)).toEqual([]);
  });

  it('matches edition names case-insensitively', () => {
    expect(getApiEditionSlug(sampleCatalog, 'forever')).toBe('forever');
    expect(getApiEditionSlug(null, 'Forever')).toBe('');
  });

  it('reads difficulties and the default difficulty from the catalog', () => {
    expect(getDifficultyOptions(sampleCatalog, 'Retail').map((option) => option.label)).toEqual([
      'LFR',
      'Normal',
      'Heroic',
      'Mythic'
    ]);
    expect(getDefaultDifficultyId(sampleCatalog, 'Retail')).toBe(5);
    expect(getDifficultyOptions(sampleCatalog, 'Forever')).toEqual([{ value: 3, label: 'Normal' }]);
    expect(getDefaultDifficultyId(sampleCatalog, 'Forever')).toBe(3);
    expect(getDifficultyOptions(sampleCatalog, 'Unknown')).toEqual([]);
    expect(getDefaultDifficultyId(sampleCatalog, 'Unknown')).toBe(0);
  });

  it('falls back to the generic icon for unknown editions', () => {
    expect(getEditionIconUrl(sampleCatalog, 'Unknown')).toBe('/images/wow/editions/classic.png');
  });

  it('uses the retail icon for retail selections', () => {
    expect(getEditionIconUrl(sampleCatalog, 'Retail')).toBe('/images/wow/editions/retail.png');
  });

  it('returns the raids for a matching edition slug', () => {
    expect(getRaidsForEdition(sampleCatalog, 'Retail')).toHaveLength(2);
    expect(getRaidsForEdition(sampleCatalog, 'Anniversary')).toHaveLength(1);
    expect(getRaidsForEdition(sampleCatalog, 'Era')).toHaveLength(1);
    expect(getRaidsForEdition(sampleCatalog, 'Unknown')).toEqual([]);
  });

  it('returns configured bosses', () => {
    const raid = sampleCatalog.instances.retail[0];

    expect(getRaidBossOptions(raid)).toEqual([
      { name: 'Boss One', slug: 'boss-one', mapped: false },
      { name: 'Boss Two', slug: 'boss-two', mapped: false }
    ]);
    expect(getRaidBossOptions(null)).toEqual([]);
  });

  it('groups raids by phase and keeps world bosses in a separate group', () => {
    const groups = groupRaidsByPhase(sampleCatalog.instances.retail);

    expect(groups.map((group) => group.label)).toEqual(['Phase 2', 'World Bosses']);
    expect(groups[0].raids[0].name).toBe('The Raid');
    expect(groups[1].raids[0].name).toBe('Azuregos');
  });

  it('keeps the Retail class roster aligned with the current expansion', () => {
    expect(getAllowedClassIds(sampleCatalog, 'Retail')).toEqual([
      1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13
    ]);
    expect(getAllowedClassIds(sampleCatalog, 'Unknown')).toEqual([]);
  });

  it('filters classes and specs by the supported Retail version', () => {
    const classes = [{ id: 1 }, { id: 2 }, { id: 6 }, { id: 10 }, { id: 11 }];
    const specs = [
      { id: 101, classId: 1 },
      { id: 102, classId: 2 },
      { id: 103, classId: 6 },
      { id: 104, classId: 10 },
      { id: 105, classId: 11 }
    ];

    expect(getAvailableClassesForVersion(classes, sampleCatalog, 'Retail')).toEqual([
      { id: 1 },
      { id: 2 },
      { id: 6 },
      { id: 10 },
      { id: 11 }
    ]);
    expect(getAvailableClassesForVersion(classes, sampleCatalog, 'Unknown')).toEqual(classes);
    expect(getAvailableSpecsForVersion(specs, sampleCatalog, 'Retail')).toEqual([
      { id: 101, classId: 1 },
      { id: 102, classId: 2 },
      { id: 103, classId: 6 },
      { id: 104, classId: 10 },
      { id: 105, classId: 11 }
    ]);
    expect(getAvailableSpecsForVersion(specs, sampleCatalog, 'Unknown')).toEqual(specs);
  });
});

describe('zone difficulties', () => {
  it('uses a Mythic+ season’s own difficulty instead of the edition’s', () => {
    const season = {
      zoneId: 55,
      slug: 'mythic-plus-season-2',
      name: 'Mythic+ Season 2',
      edition: 'retail',
      phase: 2,
      isAvailable: true,
      difficulties: [{ id: 10, name: 'Mythic+' }]
    };
    expect(getDifficultyOptions(sampleCatalog, 'Retail', season)).toEqual([
      { value: 10, label: 'Mythic+' }
    ]);
    expect(getDefaultDifficultyId(sampleCatalog, 'Retail', season)).toBe(10);
    expect(
      getDifficultyOptions(sampleCatalog, 'Retail', { ...season, difficulties: [] })
    ).toHaveLength(4);
    expect(getDefaultDifficultyId(sampleCatalog, 'Retail', null)).toBe(5);
  });
});
