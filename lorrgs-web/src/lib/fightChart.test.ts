import { describe, expect, it, vi } from 'vitest';
import type { Chart } from 'chart.js';
import { bandsPlugin, cssColor, fightChartConfig, translucent } from './fightChart';

describe('fight chart colours', () => {
  it('resolves CSS variables, keeps plain colours and falls back to grey', () => {
    const element = document.createElement('div');
    element.style.setProperty('--bd-series', ' #257de0 ');
    document.body.append(element);
    expect(cssColor(element, 'var(--bd-series)')).toBe('#257de0');
    expect(cssColor(element, '#123456')).toBe('#123456');
    expect(cssColor(element, 'var(--missing)')).toBe('#888888');
    element.remove();
  });

  it('adds transparency to hex colours only', () => {
    expect(translucent('#257de0')).toBe('#257de033');
    expect(translucent('#257de0', 0.5)).toBe('#257de080');
    expect(translucent('rgb(1, 2, 3)')).toBe('rgb(1, 2, 3)');
  });
});

describe('bands plugin', () => {
  function fakeChart(withScale = true) {
    const ctx = {
      save: vi.fn(),
      restore: vi.fn(),
      fillRect: vi.fn(),
      setLineDash: vi.fn(),
      beginPath: vi.fn(),
      moveTo: vi.fn(),
      lineTo: vi.fn(),
      stroke: vi.fn(),
      fillStyle: '',
      strokeStyle: '',
      lineWidth: 0
    };
    const chart = {
      ctx,
      chartArea: { top: 10, bottom: 110, left: 0, right: 200 },
      scales: withScale ? { x: { getPixelForValue: (value: number) => value * 2 } } : {}
    };
    return { ctx, chart: chart as unknown as Chart<'line'> };
  }

  it('shades bands and draws dashed markers across the plot', () => {
    const { ctx, chart } = fakeChart();
    const plugin = bandsPlugin(
      [{ start: 5, end: 5, color: '#f47230' }],
      [{ at: 30, color: '#f2a600' }]
    );
    (plugin.beforeDatasetsDraw as (chart: Chart<'line'>) => void)(chart);

    expect(ctx.fillRect).toHaveBeenCalledWith(10, 10, 1, 100);
    expect(ctx.fillStyle).toBe('#f472302e');
    expect(ctx.moveTo).toHaveBeenCalledWith(60, 10);
    expect(ctx.lineTo).toHaveBeenCalledWith(60, 110);
    expect(ctx.strokeStyle).toBe('#f2a600');
    expect(ctx.restore).toHaveBeenCalled();
  });

  it('does nothing before the chart has an x scale', () => {
    const { ctx, chart } = fakeChart(false);
    (
      bandsPlugin([{ start: 0, end: 1, color: '#000000' }], []).beforeDatasetsDraw as (
        chart: Chart<'line'>
      ) => void
    )(chart);
    expect(ctx.save).not.toHaveBeenCalled();
  });
});

describe('fight chart config', () => {
  const config = fightChartConfig({
    series: [
      { label: 'DPS', color: '#257de0', points: [{ x: 0, y: 400 }], fill: true, stepped: true },
      { label: 'Mana', color: '#f47230', points: [] }
    ],
    bands: [],
    markers: [],
    duration: 120,
    yLabel: 'DPS',
    yMax: 5000,
    ink: '#333333',
    grid: '#eeeeee'
  });

  it('plots each series as a thin line over the whole fight', () => {
    const [dps, mana] = config.data.datasets;
    expect(dps).toMatchObject({
      label: 'DPS',
      fill: 'origin',
      stepped: true,
      borderWidth: 2,
      pointRadius: 0
    });
    expect(mana).toMatchObject({ fill: false, stepped: false, backgroundColor: '#f4723033' });
    expect(config.options?.scales?.x).toMatchObject({ min: 0, max: 120 });
    expect(config.options?.scales?.y).toMatchObject({ min: 0, max: 5000 });
    expect(config.options?.plugins?.legend?.display).toBe(true);
    expect(config.plugins).toHaveLength(1);
  });

  it('labels time as m:ss and amounts in short form', () => {
    const scales = config.options!.scales! as Record<
      string,
      { ticks: { callback: (value: number) => string } }
    >;
    expect(scales.x.ticks.callback(90)).toBe('1:30');
    expect(scales.y.ticks.callback(12_500)).toBe('12.5k');
    const tooltip = config.options!.plugins!.tooltip!.callbacks! as unknown as {
      title: (items: { parsed: { x: number } }[]) => string;
      label: (item: { dataset: { label: string }; parsed: { y: number | null } }) => string;
    };
    expect(tooltip.title([{ parsed: { x: 61 } }])).toBe('1:01');
    expect(tooltip.title([])).toBe('0:00');
    expect(tooltip.label({ dataset: { label: 'DPS' }, parsed: { y: 455 } })).toBe('DPS: 455');
    expect(tooltip.label({ dataset: { label: 'DPS' }, parsed: { y: null } })).toBe('DPS: 0');
  });

  it('hides the legend for a single series', () => {
    const single = fightChartConfig({
      series: [{ label: 'DPS', color: '#257de0', points: [] }],
      bands: [],
      markers: [],
      duration: 60,
      yLabel: 'DPS',
      ink: '#333333',
      grid: '#eeeeee'
    });
    expect(single.options?.plugins?.legend?.display).toBe(false);
  });
});
