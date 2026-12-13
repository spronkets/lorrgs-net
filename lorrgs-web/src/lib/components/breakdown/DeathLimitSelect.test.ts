import { fireEvent, render, screen } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import DeathLimitSelect from './DeathLimitSelect.svelte';

const death = (seconds: number) => ({
  seconds,
  player: 'P',
  className: null,
  killingAbility: null
});

it('offers up to five deaths to stop at', async () => {
  render(DeathLimitSelect, { deaths: [1, 2, 3, 4, 5, 6].map(death) });
  const select = screen.getByRole('combobox', { name: 'Ignore events after' });
  expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual([
    'the whole fight',
    '1 death',
    '2 deaths',
    '3 deaths',
    '4 deaths',
    '5 deaths'
  ]);
  await fireEvent.change(select, { target: { value: '3' } });
  expect(select).toHaveValue('3');
});

it('is hidden when nobody died', () => {
  render(DeathLimitSelect, { deaths: [] });
  expect(screen.queryByRole('combobox')).not.toBeInTheDocument();
});
