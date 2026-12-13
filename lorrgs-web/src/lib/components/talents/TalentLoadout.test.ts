import { fireEvent, render, screen } from '@testing-library/svelte';
import { afterEach, expect, it, vi } from 'vitest';
import { modernTree, tabTree } from '../../testing/talentFixture';
import { loadTalentTree } from '../../talents/talentTrees';
import TalentLoadout from './TalentLoadout.svelte';

vi.mock('../../talents/talentTrees', () => ({ loadTalentTree: vi.fn() }));
afterEach(() => vi.mocked(loadTalentTree).mockReset());

it('shows the tree, hero tree and a copyable import string with a Wowhead link', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(modernTree);
  const writeText = vi
    .fn()
    .mockResolvedValueOnce(undefined)
    .mockRejectedValueOnce(new Error('denied'));
  Object.assign(navigator, { clipboard: { writeText } });
  render(TalentLoadout, { edition: 'retail', specId: 254, talents: { 11: 1, 41: 1 } });
  expect(screen.getByText('Loading talents…')).toBeInTheDocument();
  const input = await screen.findByRole('textbox', { name: 'Talent import string' });
  expect(screen.getByRole('heading')).toHaveTextContent('Talent tree · Pack Leader');
  expect(screen.getByRole('link', { name: 'Wowhead' })).toHaveAttribute(
    'href',
    `https://www.wowhead.com/talent-calc/blizzard/${(input as HTMLInputElement).value}`
  );
  await fireEvent.click(screen.getByRole('button', { name: 'Copy' }));
  expect(writeText).toHaveBeenCalledWith((input as HTMLInputElement).value);
  expect(await screen.findByRole('status')).toHaveTextContent('Copied');
  await fireEvent.click(screen.getByRole('button', { name: 'Copy' }));
  expect(await screen.findByText('Copy failed')).toBeInTheDocument();
});

it('shows tab points and no import string for three-tab trees', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(tabTree);
  render(TalentLoadout, { edition: 'forever', specId: 62, talents: { 1011: 3 } });
  expect(await screen.findByText('Talent tree · 3 / 0 / 0')).toBeInTheDocument();
  expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
});

it('says when the spec has no tree', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(null);
  render(TalentLoadout, { edition: 'retail', specId: 1, talents: { 1: 1 } });
  expect(await screen.findByText('No talent tree for this spec')).toBeInTheDocument();
});
