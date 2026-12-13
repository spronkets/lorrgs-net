import { afterEach, expect, it, vi } from 'vitest';
import { get } from './common/http/apiClient';
import { clearGameCatalogs, cooldownsById, loadGameCatalog } from './gameData';
import type { GameCatalog } from './models/GameCatalog';

vi.mock('./common/http/apiClient', () => ({ get: vi.fn() }));

afterEach(() => {
  clearGameCatalogs();
  vi.mocked(get).mockReset();
});

const spell = (id: number, cooldown: number, variations: number[] = []) => ({
  id,
  name: `Spell ${id}`,
  icon: '',
  cooldown,
  duration: 0,
  color: '',
  show: true,
  variations,
  tags: [],
  event: 'cast',
  roles: []
});

it('loads each edition once and shares the result', async () => {
  vi.mocked(get).mockResolvedValue({ version: 'retail' });
  const [first, second] = await Promise.all([
    loadGameCatalog(' Retail '),
    loadGameCatalog('retail')
  ]);
  expect(first).toBe(second);
  expect(get).toHaveBeenCalledTimes(1);
  expect(get).toHaveBeenCalledWith('/worlddata/game-data?edition=retail');
});

it('gives null for no edition or a failed load', async () => {
  expect(await loadGameCatalog('')).toBeNull();
  vi.mocked(get).mockRejectedValue(new Error('404'));
  expect(await loadGameCatalog('cata')).toBeNull();
});

it('maps every spell and variation with a cooldown, keeping the first definition', () => {
  const catalog: GameCatalog = {
    version: 'retail',
    source: '',
    classes: [
      {
        id: 3,
        name: 'Hunter',
        color: '',
        spells: [spell(1, 120, [11])],
        specs: [
          { id: 254, name: 'Marksmanship', role: 'rdps', spells: [spell(2, 0), spell(1, 999)] }
        ]
      }
    ],
    racials: [spell(3, 180)],
    externals: [spell(4, 120)],
    potions: [
      {
        id: 5,
        name: 'Potion',
        icon: '',
        item: null,
        cooldown: 300,
        duration: 30,
        variations: [55],
        roles: []
      }
    ],
    foods: [],
    flasks: []
  };
  expect([...cooldownsById(catalog)]).toEqual([
    [1, 120],
    [11, 120],
    [3, 180],
    [4, 120],
    [5, 300],
    [55, 300]
  ]);
  expect(cooldownsById(null).size).toBe(0);
});
