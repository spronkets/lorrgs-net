import type { ChartConfiguration } from 'chart.js';

/** Chart.js stand-in for jsdom, which has no canvas. Records every chart made and destroyed. */
export class FakeChart {
  static created: FakeChart[] = [];
  static register() {}

  destroyed = false;

  constructor(
    public canvas: HTMLCanvasElement,
    public config: ChartConfiguration<'line'>
  ) {
    FakeChart.created.push(this);
  }

  destroy() {
    this.destroyed = true;
  }
}

export const chartModuleMock = {
  Chart: FakeChart,
  Filler: {},
  Legend: {},
  LineController: {},
  LineElement: {},
  LinearScale: {},
  PointElement: {},
  Tooltip: {}
};
