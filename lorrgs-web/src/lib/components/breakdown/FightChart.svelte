<script lang="ts">
  import {
    Chart,
    Filler,
    Legend,
    LineController,
    LineElement,
    LinearScale,
    PointElement,
    Tooltip
  } from 'chart.js';
  import {
    cssColor,
    fightChartConfig,
    type ChartBand,
    type ChartMarker,
    type ChartSeries
  } from '../../fightChart';

  Chart.register(LineController, LineElement, PointElement, LinearScale, Filler, Tooltip, Legend);

  interface Props {
    /** What the chart shows, for screen readers. */
    label: string;
    series: ChartSeries[];
    bands?: ChartBand[];
    markers?: ChartMarker[];
    duration: number;
    yLabel: string;
    yMax?: number;
    height?: number;
  }

  let {
    label,
    series,
    bands = [],
    markers = [],
    duration,
    yLabel,
    yMax = undefined,
    height = 220
  }: Props = $props();

  let canvas: HTMLCanvasElement;

  $effect(() => {
    const color = (value: string) => cssColor(canvas, value);
    const chart = new Chart(
      canvas,
      fightChartConfig({
        series: series.map((line) => ({ ...line, color: color(line.color) })),
        bands: bands.map((band) => ({ ...band, color: color(band.color) })),
        markers: markers.map((marker) => ({ ...marker, color: color(marker.color) })),
        duration,
        yLabel,
        yMax,
        ink: color('var(--bd-ink-soft)'),
        grid: color('var(--bd-grid)')
      })
    );
    return () => chart.destroy();
  });
</script>

<div class="fight-chart" style:height={`${height}px`} role="img" aria-label={label}>
  <canvas bind:this={canvas} aria-hidden="true"></canvas>
</div>

<style>
  .fight-chart {
    position: relative;
    width: 100%;
  }
</style>
