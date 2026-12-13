import { fireEvent, render, screen } from '@testing-library/svelte';
import { expect, it, vi } from 'vitest';
import MetricSelect from './MetricSelect.svelte';

it('shows each metric with the chosen one pressed and reports a new choice', async () => {
  const onselect = vi.fn();
  render(MetricSelect, { metrics: ['hps', 'dps', 'bossdps'], value: 'hps', onselect });

  expect(screen.getByRole('button', { name: /Healing/ })).toHaveAttribute('aria-pressed', 'true');
  expect(screen.getByRole('button', { name: /Boss damage/ })).toHaveAttribute(
    'aria-pressed',
    'false'
  );
  await fireEvent.click(screen.getByRole('button', { name: /Boss damage/ }));
  expect(onselect).toHaveBeenCalledWith('bossdps');
  expect(screen.getByRole('button', { name: /^.?\s*Damage/ })).toBeInTheDocument();
});

it('hides itself when the role has only one metric', () => {
  render(MetricSelect, { metrics: ['dps'], value: 'dps', onselect: vi.fn() });
  expect(screen.queryByRole('group', { name: 'Ranking metric' })).not.toBeInTheDocument();
});
