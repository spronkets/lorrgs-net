import { fireEvent, render, screen } from '@testing-library/svelte';
import { afterEach, expect, it, vi } from 'vitest';
import type { RankingReport } from '../../models/RankingReport';
import { modernTree } from '../../testing/talentFixture';
import { loadTalentTree } from '../../talents/talentTrees';
import TalentFilterMenu from './TalentFilterMenu.svelte';

vi.mock('../../talents/talentTrees', () => ({ loadTalentTree: vi.fn() }));
afterEach(() => vi.mocked(loadTalentTree).mockReset());

const report = (talents?: Record<string, number>) =>
  ({ players: [{ talents }] }) as unknown as RankingReport;
const reports = [report({ 21: 1, 11: 1 }), report({ 22: 1, 11: 1 }), report()];

function setup(filter = {}) {
  const onchange = vi.fn();
  render(TalentFilterMenu, {
    edition: 'retail',
    specSlug: 'marksmanship-hunter',
    classSlug: 'hunter',
    reports,
    filter,
    onchange
  });
  return onchange;
}

it('loads the tree when opened and explains the clicks', async () => {
  let resolve: (tree: typeof modernTree) => void = () => {};
  vi.mocked(loadTalentTree).mockReturnValue(new Promise((done) => (resolve = done)));
  setup();
  expect(loadTalentTree).not.toHaveBeenCalled();
  await fireEvent.click(screen.getByRole('button', { name: 'Talents' }));
  expect(screen.getByText('Loading talents…')).toBeInTheDocument();
  resolve(modernTree);
  expect(
    await screen.findByRole('button', { name: /^Left Choice: 50% of players/ })
  ).toBeInTheDocument();
  expect(screen.getByText(/right click/)).toBeInTheDocument();
  await fireEvent.click(screen.getByRole('button', { name: 'Talents' }));
  expect(screen.queryByRole('group', { name: 'Talent filter' })).not.toBeInTheDocument();
});

it('lists the chosen talents to switch or remove, and the hidden players', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(modernTree);
  const onchange = setup({ 21: 'with', 999: 'without' });
  await fireEvent.click(screen.getByRole('button', { name: 'Talents (2)' }));
  await screen.findByRole('button', { name: 'With Left Choice' });
  expect(screen.getByText('1 players without talent data hidden')).toBeInTheDocument();

  await fireEvent.click(screen.getByRole('button', { name: 'With Left Choice' }));
  expect(onchange).toHaveBeenLastCalledWith({ 21: 'without', 999: 'without' });
  await fireEvent.click(screen.getByRole('button', { name: 'Remove 999' }));
  expect(onchange).toHaveBeenLastCalledWith({ 21: 'with' });
  await fireEvent.click(screen.getByRole('button', { name: /^Right Choice/ }));
  expect(onchange).toHaveBeenLastCalledWith({ 22: 'with', 999: 'without' });
  await fireEvent.contextMenu(screen.getByRole('button', { name: /^Left Choice/ }));
  expect(onchange).toHaveBeenLastCalledWith({ 999: 'without' });
  await fireEvent.click(screen.getByRole('button', { name: 'Clear' }));
  expect(onchange).toHaveBeenLastCalledWith({});
});

it('says when the spec has no tree', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(null);
  setup();
  await fireEvent.click(screen.getByRole('button', { name: 'Talents' }));
  expect(await screen.findByText('No talent tree for this spec')).toBeInTheDocument();
});

it('lists the popular builds and filters to one', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(modernTree);
  const onchange = vi.fn();
  const builds = [
    report({ 21: 1, 11: 1 }),
    report({ 21: 1, 11: 1 }),
    report({ 22: 1, 11: 1 }),
    report({ 22: 1, 11: 1 }),
    report({ 22: 1 }),
    report({ 23: 1 })
  ];
  const { rerender } = render(TalentFilterMenu, {
    edition: 'retail',
    specSlug: 'marksmanship-hunter',
    classSlug: 'hunter',
    reports: builds,
    filter: {},
    onchange
  });
  await fireEvent.click(screen.getByRole('button', { name: 'Talents' }));
  await screen.findByRole('button', { name: /^Left Choice/ });
  const list = screen.getByRole('region', { name: 'Popular builds' });
  expect(list).toHaveTextContent('2 players (33%) · best #1 · most popular');
  expect(list).toHaveTextContent(
    '2 players (33%) · best #3 · vs build 1: +Right Choice, −Left Choice'
  );
  expect(list).not.toHaveTextContent('best #5');
  await fireEvent.click(screen.getByRole('button', { name: 'Build 2' }));
  expect(onchange).toHaveBeenCalledWith({ 21: 'without', 22: 'with', 11: 'with', 23: 'without' });
  await rerender({ filter: { 21: 'without', 22: 'with', 11: 'with', 23: 'without' } });
  expect(screen.getByRole('button', { name: 'Build 2' })).toHaveAttribute('aria-pressed', 'true');
  await fireEvent.click(screen.getByRole('button', { name: 'Build 2' }));
  expect(onchange).toHaveBeenLastCalledWith({});
});
