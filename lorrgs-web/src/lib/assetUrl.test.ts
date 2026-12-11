import { describe, expect, it } from 'vitest';
import { assetUrl } from './assetUrl';

describe('assetUrl', () => {
  it('serves public files from the site root by default (dev and tests)', () => {
    expect(assetUrl('images/wow/editions/forever.png')).toBe('/images/wow/editions/forever.png');
  });

  it('prefixes the GitHub Pages sub-path so images resolve there', () => {
    expect(assetUrl('images/wow/editions/forever.png', '/lorrgs-net/')).toBe(
      '/lorrgs-net/images/wow/editions/forever.png'
    );
    expect(assetUrl('/images/wow', '/lorrgs-net')).toBe('/lorrgs-net/images/wow');
  });
});
