import { afterEach, expect, it, vi } from 'vitest';
import { get } from '../common/http/apiClient';
import { clearTalentTrees, editionHasTalents, loadTalentTree } from './talentTrees';

vi.mock('../common/http/apiClient', () => ({ get: vi.fn() }));

afterEach(() => {
  clearTalentTrees();
  vi.mocked(get).mockReset();
});

it('only Retail and WoW Forever have talent trees', () => {
  expect([
    editionHasTalents(' Retail'),
    editionHasTalents('forever'),
    editionHasTalents('anniversary'),
    editionHasTalents(null)
  ]).toEqual([true, true, false, false]);
});

it('loads each tree once and retries after a failure', async () => {
  vi.mocked(get).mockResolvedValue({ spec_id: 62 });
  const [first, second] = await Promise.all([
    loadTalentTree('Retail', 62),
    loadTalentTree('retail', 62)
  ]);
  expect(first).toBe(second);
  expect(get).toHaveBeenCalledWith('/worlddata/talent-tree?edition=retail&specId=62');
  expect(get).toHaveBeenCalledTimes(1);

  vi.mocked(get).mockRejectedValueOnce(new Error('404'));
  expect(await loadTalentTree('forever', 63)).toBeNull();
  expect(await loadTalentTree('forever', 63)).toEqual({ spec_id: 62 });
  expect(await loadTalentTree('anniversary', 62)).toBeNull();
  expect(await loadTalentTree('retail', 0)).toBeNull();
  expect(get).toHaveBeenCalledTimes(3);
});

it('asks for a ranked spec by slug, which the edition resolves to its own tree', async () => {
  vi.mocked(get).mockResolvedValue({ spec_id: 254 });
  await loadTalentTree('Forever', ' marksmanship-hunter ');
  expect(get).toHaveBeenCalledWith(
    '/worlddata/talent-tree?edition=forever&spec=marksmanship-hunter'
  );
  expect(await loadTalentTree('forever', '  ')).toBeNull();
  expect(await loadTalentTree('anniversary', 'marksmanship-hunter')).toBeNull();
  expect(get).toHaveBeenCalledTimes(1);
});
