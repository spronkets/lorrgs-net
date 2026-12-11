import { describe, expect, it } from 'vitest';
import appsettingsJson from '../../../../Lorrgs.Api/appsettings.json?raw';
import { TEST_EDITIONS } from './editionFixtures';

type EditionSeed = {
  Slug: string;
  Name: string;
  ApiSlug: string;
  Icon: string;
  Order: number;
  ActivePhase: number;
  Hidden?: boolean;
  ClassIds: number[];
  Difficulties: { Id: number; Name: string }[];
  DefaultDifficultyId: number;
};

const configuredEditions = (
  JSON.parse(appsettingsJson) as { Editions: EditionSeed[] }
).Editions.filter((edition) => !edition.Hidden).sort((left, right) => left.Order - right.Order);

const editionIcons = Object.keys(
  import.meta.glob('/public/images/wow/editions/*', { query: '?url', import: 'default' })
).map((path) => path.split('/').pop());

describe('edition fixtures', () => {
  it('mirror the editions the backend serves from appsettings.json', () => {
    expect(TEST_EDITIONS).toEqual(
      configuredEditions.map((edition) => ({
        slug: edition.Slug,
        name: edition.Name,
        apiSlug: edition.ApiSlug,
        icon: edition.Icon,
        order: edition.Order,
        activePhase: edition.ActivePhase,
        classIds: edition.ClassIds,
        difficulties: edition.Difficulties.map((difficulty) => ({
          id: difficulty.Id,
          name: difficulty.Name
        })),
        defaultDifficultyId: edition.DefaultDifficultyId
      }))
    );
  });

  it('reference edition icons that exist in public/images/wow/editions', () => {
    for (const edition of configuredEditions) {
      expect(editionIcons, `${edition.Name} icon`).toContain(edition.Icon);
    }
  });
});
