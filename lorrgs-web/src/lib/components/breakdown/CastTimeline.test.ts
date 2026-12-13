import { fireEvent, render, screen } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import CastTimeline from './CastTimeline.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

it('groups lanes into cooldowns, buff windows, procs and rotation with a mark per cast', () => {
  const { container } = render(CastTimeline, { breakdown: breakdownFixture(), duration: 120 });

  expect(
    [...container.querySelectorAll('.names .group')].map((group) => group.textContent)
  ).toEqual(['Cooldowns', 'Buff windows', 'Procs', 'Rotation']);
  expect(
    [...container.querySelectorAll('.names .name span')].map((name) => name.textContent)
  ).toEqual(['Rapid Fire', 'Rapid Fire', 'Quick Shots', 'Auto Shot', 'Aimed Shot']);
  expect(screen.getByTitle('Aimed Shot at 0:09 (2.5 s cast)')).toHaveStyle({
    left: '5.416666666666666%'
  });
  expect(screen.getByTitle('Auto Shot at 0:02')).toBeInTheDocument();
  expect(screen.getByTitle('Rapid Fire 0:05 to 0:20')).toBeInTheDocument();
  expect(screen.getByTitle('Quick Shots 0:30 to 1:18')).toBeInTheDocument();
  expect([...container.querySelectorAll('.axis span')].map((tick) => tick.textContent)).toEqual([
    '0:00',
    '1:00',
    '2:00'
  ]);
});

it('zooms the tracks without moving the lane names', async () => {
  const { container } = render(CastTimeline, { breakdown: breakdownFixture(), duration: 120 });
  const tracks = container.querySelector('.tracks') as HTMLElement;
  expect(tracks.style.width).toBe('100%');

  await fireEvent.click(screen.getByRole('button', { name: '4×' }));

  expect(tracks.style.width).toBe('400%');
  expect(screen.getByRole('button', { name: '4×' })).toHaveAttribute('aria-pressed', 'true');
  expect(screen.getByRole('button', { name: '1×' })).toHaveAttribute('aria-pressed', 'false');
});
