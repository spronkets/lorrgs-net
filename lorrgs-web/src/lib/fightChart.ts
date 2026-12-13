import type { Chart, ChartConfiguration, Plugin } from 'chart.js';
import { formatAmount, formatClock } from './breakdownUtils';

/** A line over the fight; x is seconds into the fight. Colours may be CSS custom properties: var(--name). */
export interface ChartSeries {
  label: string;
  color: string;
  points: { x: number; y: number }[];
  fill?: boolean;
  stepped?: boolean;
}

/** A shaded stretch of the fight, such as a cooldown window. */
export interface ChartBand {
  start: number;
  end: number;
  color: string;
}

/** A dashed vertical line at one moment, such as a potion. */
export interface ChartMarker {
  at: number;
  color: string;
}

/** Resolves var(--name) against an element; canvas can't read CSS variables itself. */
export function cssColor(element: Element, color: string): string {
  const match = /^var\((--[\w-]+)\)$/.exec(color.trim());
  if (!match) return color;
  return getComputedStyle(element).getPropertyValue(match[1]).trim() || '#888888';
}

/** A translucent version of a #rrggbb colour for area fills; other colour formats are left as they are. */
export function translucent(color: string, alpha = 0.2): string {
  if (!/^#[0-9a-f]{6}$/i.test(color)) return color;
  return `${color}${Math.round(alpha * 255)
    .toString(16)
    .padStart(2, '0')}`;
}

/** Draws bands behind the lines and markers across the plot. */
export function bandsPlugin(bands: ChartBand[], markers: ChartMarker[]): Plugin<'line'> {
  return {
    id: 'fightBands',
    beforeDatasetsDraw(chart: Chart<'line'>) {
      const { ctx, chartArea, scales } = chart;
      const x = scales.x;
      if (!x || !chartArea) return;
      const height = chartArea.bottom - chartArea.top;
      ctx.save();
      for (const band of bands) {
        const left = x.getPixelForValue(band.start);
        const right = x.getPixelForValue(band.end);
        ctx.fillStyle = translucent(band.color, 0.18);
        ctx.fillRect(left, chartArea.top, Math.max(right - left, 1), height);
      }
      ctx.lineWidth = 2;
      ctx.setLineDash([4, 3]);
      for (const marker of markers) {
        const at = x.getPixelForValue(marker.at);
        ctx.strokeStyle = marker.color;
        ctx.beginPath();
        ctx.moveTo(at, chartArea.top);
        ctx.lineTo(at, chartArea.bottom);
        ctx.stroke();
      }
      ctx.restore();
    }
  };
}

export interface FightChartOptions {
  series: ChartSeries[];
  bands: ChartBand[];
  markers: ChartMarker[];
  duration: number;
  yLabel: string;
  yMax?: number;
  ink: string;
  grid: string;
}

export function fightChartConfig(options: FightChartOptions): ChartConfiguration<'line'> {
  const axisTicks = { color: options.ink };
  return {
    type: 'line',
    data: {
      datasets: options.series.map((series) => ({
        label: series.label,
        data: series.points,
        borderColor: series.color,
        backgroundColor: translucent(series.color),
        fill: series.fill ? 'origin' : false,
        stepped: series.stepped ?? false,
        borderWidth: 2,
        pointRadius: 0,
        pointHitRadius: 6,
        tension: 0
      }))
    },
    options: {
      animation: false,
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'nearest', axis: 'x', intersect: false },
      scales: {
        x: {
          type: 'linear',
          min: 0,
          max: options.duration,
          ticks: {
            ...axisTicks,
            maxTicksLimit: 10,
            callback: (value) => formatClock(Number(value))
          },
          grid: { color: options.grid }
        },
        y: {
          min: 0,
          max: options.yMax,
          title: { display: true, text: options.yLabel, color: options.ink },
          ticks: { ...axisTicks, callback: (value) => formatAmount(Number(value)) },
          grid: { color: options.grid }
        }
      },
      plugins: {
        legend: { display: options.series.length > 1, labels: { color: options.ink } },
        tooltip: {
          callbacks: {
            title: (items) => formatClock(items[0]?.parsed.x ?? 0),
            label: (item) => `${item.dataset.label}: ${formatAmount(item.parsed.y ?? 0)}`
          }
        }
      }
    },
    plugins: [bandsPlugin(options.bands, options.markers)]
  };
}
