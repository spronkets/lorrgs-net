import { render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import BuffPanel from './BuffPanel.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

it('groups buffs by where they came from, with uptime, applications and windows', () => {
  render(BuffPanel, { buffs: breakdownFixture().buffs, duration: 120 });

  expect(screen.getAllByRole('heading').map((heading) => heading.textContent)).toEqual([
    'Your cooldowns',
    'Procs',
    'Consumables',
    'From others'
  ]);
  const cooldowns = screen.getByRole('region', { name: 'Your cooldowns' });
  expect(within(cooldowns).getByText('25.0%').parentElement).toHaveTextContent('25.0% · 2×');
  expect(within(cooldowns).getByTitle('1:15 to 1:30')).toHaveStyle({
    left: '62.5%',
    width: '12.5%'
  });
  expect(
    within(screen.getByRole('region', { name: 'Procs' })).getByText('Quick Shots')
  ).toBeInTheDocument();
});

it('says when no buffs changed', () => {
  render(BuffPanel, { buffs: [], duration: 120 });
  expect(screen.getByText('No buffs changed during the fight.')).toBeInTheDocument();
});
