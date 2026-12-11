import type { RaidEdition } from '../models/RaidEdition';

const classicClasses = [1, 2, 3, 4, 5, 7, 8, 9, 11];
const normalOnly = [{ id: 3, name: 'Normal' }];

/** Mirrors the editions the backend raid catalog serves from Lorrgs.Api/appsettings.json. */
export const TEST_EDITIONS: RaidEdition[] = [
  {
    slug: 'forever',
    name: 'Forever',
    apiSlug: 'forever',
    icon: 'forever.png',
    order: 1,
    activePhase: 1,
    classIds: classicClasses,
    difficulties: normalOnly,
    defaultDifficultyId: 3
  },
  {
    slug: 'anniversary',
    name: 'Anniversary',
    apiSlug: 'anniversary',
    icon: 'anniversary.png',
    order: 2,
    activePhase: 4,
    classIds: classicClasses,
    difficulties: normalOnly,
    defaultDifficultyId: 3
  },
  {
    slug: 'mop',
    name: 'Mists of Pandaria',
    apiSlug: 'mop',
    icon: 'mop-classic.png',
    order: 3,
    activePhase: 3,
    classIds: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11],
    difficulties: [
      { id: 2, name: 'LFR' },
      { id: 3, name: 'Normal' },
      { id: 4, name: 'Heroic' }
    ],
    defaultDifficultyId: 3
  },
  {
    slug: 'classic',
    name: 'Era',
    apiSlug: 'era',
    icon: 'era.png',
    order: 4,
    activePhase: 6,
    classIds: classicClasses,
    difficulties: normalOnly,
    defaultDifficultyId: 3
  },
  {
    slug: 'classic_sod',
    name: 'Season of Discovery',
    apiSlug: 'classic_sod',
    icon: 'sod-classic.png',
    order: 5,
    activePhase: 7,
    classIds: classicClasses,
    difficulties: normalOnly,
    defaultDifficultyId: 3
  },
  {
    slug: 'retail',
    name: 'Retail',
    apiSlug: 'retail',
    icon: 'retail.png',
    order: 6,
    activePhase: 3,
    classIds: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13],
    difficulties: [
      { id: 2, name: 'LFR' },
      { id: 3, name: 'Normal' },
      { id: 4, name: 'Heroic' },
      { id: 5, name: 'Mythic' }
    ],
    defaultDifficultyId: 5
  }
];

/**
 * Synthetic editions whose values match no real edition, so tests prove each value flows from
 * the catalog rather than from leftover hardcoding. Listed out of order on purpose: display
 * order must come from `order`. "Empty Edition" sorts first but has no raids.
 */
export const EMPTY_EDITION: RaidEdition = {
  slug: 'empty-catalog',
  name: 'Empty Edition',
  apiSlug: 'empty-api',
  icon: 'empty-icon.png',
  order: 1,
  activePhase: 1,
  classIds: [2],
  difficulties: [{ id: 3, name: 'Normal' }],
  defaultDifficultyId: 3
};

export const CUSTOM_EDITION: RaidEdition = {
  slug: 'custom-catalog',
  name: 'Custom Edition',
  apiSlug: 'custom-api',
  icon: 'custom-icon.png',
  order: 2,
  activePhase: 1,
  classIds: [2],
  difficulties: [
    { id: 7, name: 'Story' },
    { id: 9, name: 'Ascended' }
  ],
  defaultDifficultyId: 9
};

export const LATER_EDITION: RaidEdition = {
  slug: 'later-catalog',
  name: 'Later Edition',
  apiSlug: 'later-api',
  icon: 'later-icon.png',
  order: 3,
  activePhase: 1,
  classIds: [3],
  difficulties: [{ id: 3, name: 'Normal' }],
  defaultDifficultyId: 3
};

/** Declaration order differs from display order (Empty, Custom, Later). */
export const CUSTOM_EDITIONS: RaidEdition[] = [LATER_EDITION, CUSTOM_EDITION, EMPTY_EDITION];

export const CUSTOM_EDITION_ORDER = ['Empty Edition', 'Custom Edition', 'Later Edition'];
