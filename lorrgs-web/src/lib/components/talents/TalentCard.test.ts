import { render, screen } from '@testing-library/svelte';
import { afterEach, expect, it, vi } from 'vitest';
import { modernTree, tabTree } from '../../testing/talentFixture';
import { loadTalentTree } from '../../talents/talentTrees';
import TalentCard from './TalentCard.svelte';

vi.mock('../../talents/talentTrees', () => ({ loadTalentTree: vi.fn() }));

const anchor = { top: 100, bottom: 120, left: 50, right: 150, width: 100, height: 20 } as DOMRect;
const props = {
  edition: 'retail',
  specSlug: 'marksmanship-hunter',
  classSlug: 'hunter',
  playerName: 'Arrowfall',
  anchor
};

afterEach(() => vi.mocked(loadTalentTree).mockReset());

it('shows the player, their hero tree and their talents below the name', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(modernTree);
  render(TalentCard, { props: { ...props, talents: { 31: 1, 11: 1 } } });
  expect(screen.getByText('Loading talents…')).toBeInTheDocument();
  expect(await screen.findByRole('img', { name: 'Talent tree' })).toBeInTheDocument();
  expect(screen.getByText('Arrowfall')).toBeInTheDocument();
  expect(screen.getByText('Sentinel', { selector: '.hero' })).toBeInTheDocument();
  const card = screen.getByRole('tooltip');
  expect(card).toHaveClass('class-accent', 'hunter');
  expect(card.style.top).toBe('128px');
  expect(loadTalentTree).toHaveBeenCalledWith('retail', 'marksmanship-hunter');
});

it('goes above the name without room below and shows tab points', async () => {
  vi.mocked(loadTalentTree).mockResolvedValue(tabTree);
  const low = { ...anchor, top: window.innerHeight - 10, bottom: window.innerHeight };
  render(TalentCard, { props: { ...props, anchor: low, talents: { 1011: 5, 2011: 2 } } });
  expect(await screen.findByText('5 / 2 / 0')).toBeInTheDocument();
  expect(screen.getByRole('tooltip').style.top).toBe(`${window.innerHeight - 18}px`); // above the name
});

it('says when there are no talents or no tree', async () => {
  const { unmount } = render(TalentCard, { props: { ...props, talents: {} } });
  expect(screen.getByText('No talent data for this fight')).toBeInTheDocument();
  expect(loadTalentTree).not.toHaveBeenCalled();
  unmount();
  vi.mocked(loadTalentTree).mockResolvedValue(null);
  render(TalentCard, { props: { ...props, talents: { 11: 1 } } });
  expect(await screen.findByText('No talent tree for this spec')).toBeInTheDocument();
});
