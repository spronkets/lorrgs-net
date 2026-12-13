import { render, screen } from '@testing-library/svelte';
import { beforeEach, expect, it, vi } from 'vitest';
import FightChart from './FightChart.svelte';
import { FakeChart } from '../../testing/chartMock';

vi.mock('chart.js', async () => (await import('../../testing/chartMock')).chartModuleMock);

beforeEach(() => {
  FakeChart.created = [];
});

const props = {
  label: 'DPS across the fight',
  duration: 120,
  yLabel: 'DPS',
  series: [{ label: 'DPS', color: '#257de0', points: [{ x: 0, y: 1 }] }]
};

it('draws a labelled chart with colours resolved for the canvas', () => {
  const { container } = render(FightChart, {
    ...props,
    height: 300,
    yMax: 900,
    bands: [{ start: 1, end: 2, color: 'var(--missing)' }],
    markers: [{ at: 3, color: '#f2a600' }]
  });

  const figure = screen.getByRole('img', { name: 'DPS across the fight' });
  expect(figure).toHaveStyle({ height: '300px' });
  expect(container.querySelector('canvas')).toHaveAttribute('aria-hidden', 'true');
  const [chart] = FakeChart.created;
  expect(chart.canvas).toBe(container.querySelector('canvas'));
  expect(chart.config.data.datasets[0].borderColor).toBe('#257de0');
  expect(chart.config.options?.scales?.y).toMatchObject({ max: 900 });
  expect((chart.config.options?.scales?.y as { title: { color: string } }).title.color).toBe(
    '#888888'
  );
});

it('rebuilds the chart when its data changes and cleans up on unmount', async () => {
  const { rerender, unmount } = render(FightChart, props);
  await rerender({ ...props, duration: 60 });
  expect(FakeChart.created).toHaveLength(2);
  expect(FakeChart.created[0].destroyed).toBe(true);
  unmount();
  expect(FakeChart.created[1].destroyed).toBe(true);
});
