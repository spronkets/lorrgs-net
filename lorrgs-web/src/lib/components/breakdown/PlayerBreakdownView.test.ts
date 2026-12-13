import { fireEvent, render, screen } from '@testing-library/svelte';
import { expect, it, vi } from 'vitest';
import PlayerBreakdownView from './PlayerBreakdownView.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

vi.mock('chart.js', async () => (await import('../../testing/chartMock')).chartModuleMock);

const props = {
  breakdown: breakdownFixture(),
  duration: 120,
  parsePercentile: 99,
  healer: false,
  edition: 'forever'
};

it.each([
  ['Overview', 'Worth a look'],
  ['Timeline', 'Zoom'],
  ['Abilities', 'Typical gap'],
  ['Resources', 'Spent by ability'],
  ['Cooldowns', /spells it doesn.t\s+define show only when/],
  ['Buffs and procs', 'Your cooldowns'],
  ['Consumables', 'At the pull'],
  ['Character', 'Gear · item level 61.2'],
  ['Survival', 'This log has no damage taken, deaths or defensives for the player.'],
  ['Raid', 'This log has no pull information for the raid.']
])('shows the %s section when its tab is chosen', async (tab, text) => {
  render(PlayerBreakdownView, props);
  await fireEvent.click(screen.getByRole('tab', { name: tab }));

  expect(screen.getByRole('tab', { name: tab })).toHaveAttribute('aria-selected', 'true');
  expect(screen.getByRole('tabpanel')).toHaveAttribute(
    'aria-labelledby',
    screen.getByRole('tab', { name: tab }).id
  );
  expect(screen.getAllByText(text)[0]).toBeInTheDocument();
});

it('moves between tabs with the arrow keys, wrapping at the ends', async () => {
  render(PlayerBreakdownView, props);
  const tabs = screen.getByRole('tablist');

  await fireEvent.keyDown(tabs, { key: 'ArrowLeft' });
  expect(screen.getByRole('tab', { name: 'Raid' })).toHaveAttribute('aria-selected', 'true');
  expect(screen.getByRole('tab', { name: 'Raid' })).toHaveFocus();
  await fireEvent.keyDown(tabs, { key: 'ArrowRight' });
  expect(screen.getByRole('tab', { name: 'Overview' })).toHaveAttribute('aria-selected', 'true');
  await fireEvent.keyDown(tabs, { key: 'Enter' });
  expect(screen.getByRole('tab', { name: 'Overview' })).toHaveAttribute('aria-selected', 'true');
  expect(screen.getByRole('tab', { name: 'Timeline' })).toHaveAttribute('tabindex', '-1');
});
