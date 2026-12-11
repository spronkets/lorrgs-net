import { describe, expect, it } from 'vitest';

/**
 * The edition selector centres logos by fitting the whole file, so each logo file must be trimmed to
 * its artwork (no transparent margin on any side) and kept small. Trim new logos before adding them.
 */
const MAX_WIDTH = 640;
const MAX_HEIGHT = 480;
const ALPHA_THRESHOLD = 16;

const logoDataUrls = import.meta.glob<string>('/public/images/wow/editions/*.png', {
  query: '?inline',
  import: 'default',
  eager: true
});

function bytesOf(dataUrl: string): Uint8Array {
  const binary = atob(dataUrl.slice(dataUrl.indexOf(',') + 1));
  return Uint8Array.from(binary, (char) => char.charCodeAt(0));
}

async function inflate(data: Uint8Array): Promise<Uint8Array> {
  const source = new ReadableStream<BufferSource>({
    start(controller) {
      controller.enqueue(new Uint8Array(data));
      controller.close();
    }
  });
  const reader = source.pipeThrough(new DecompressionStream('deflate')).getReader();
  const parts: Uint8Array[] = [];
  for (let next = await reader.read(); !next.done; next = await reader.read())
    parts.push(next.value);
  const output = new Uint8Array(parts.reduce((total, part) => total + part.length, 0));
  parts.reduce((position, part) => (output.set(part, position), position + part.length), 0);
  return output;
}

/** Decodes an 8-bit RGBA, non-interlaced PNG (the format the logos are saved in). */
async function decodeRgba(file: Uint8Array) {
  const view = new DataView(file.buffer, file.byteOffset, file.byteLength);
  const width = view.getUint32(16);
  const height = view.getUint32(20);
  expect([file[24], file[25], file[28]], 'PNG must be 8-bit RGBA, not interlaced').toEqual([
    8, 6, 0
  ]);
  const chunks: Uint8Array[] = [];
  for (let offset = 8; offset < file.length;) {
    const length = view.getUint32(offset);
    const type = String.fromCharCode(...file.subarray(offset + 4, offset + 8));
    if (type === 'IDAT') chunks.push(file.subarray(offset + 8, offset + 8 + length));
    offset += 12 + length;
  }
  const compressed = new Uint8Array(chunks.reduce((total, chunk) => total + chunk.length, 0));
  chunks.reduce((position, chunk) => (compressed.set(chunk, position), position + chunk.length), 0);
  const raw = await inflate(compressed);
  const stride = width * 4;
  const pixels = new Uint8Array(height * stride);
  for (let y = 0; y < height; y++) {
    const filter = raw[y * (stride + 1)];
    const line = raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1));
    const row = pixels.subarray(y * stride, (y + 1) * stride);
    const previous = y > 0 ? pixels.subarray((y - 1) * stride, y * stride) : new Uint8Array(stride);
    for (let x = 0; x < stride; x++) {
      const left = x >= 4 ? row[x - 4] : 0;
      const up = previous[x];
      const upLeft = x >= 4 ? previous[x - 4] : 0;
      let value = line[x];
      if (filter === 1) value += left;
      else if (filter === 2) value += up;
      else if (filter === 3) value += (left + up) >> 1;
      else if (filter === 4) {
        const p = left + up - upLeft;
        const [pa, pb, pc] = [Math.abs(p - left), Math.abs(p - up), Math.abs(p - upLeft)];
        value += pa <= pb && pa <= pc ? left : pb <= pc ? up : upLeft;
      }
      row[x] = value & 255;
    }
  }
  return { width, height, alpha: (x: number, y: number) => pixels[y * stride + x * 4 + 3] };
}

const logos = Object.entries(logoDataUrls).map(([path, url]) => [path.split('/').pop()!, url]);

describe('edition logo files', () => {
  it('exist', () => expect(logos.length).toBeGreaterThan(0));

  it.each(logos)('%s is trimmed to its artwork and no larger than 640x480', async (_, url) => {
    const { width, height, alpha } = await decodeRgba(bytesOf(url));
    expect(width, 'width').toBeLessThanOrEqual(MAX_WIDTH);
    expect(height, 'height').toBeLessThanOrEqual(MAX_HEIGHT);
    const rowHasArt = (y: number) =>
      Array.from({ length: width }, (_, x) => x).some((x) => alpha(x, y) > ALPHA_THRESHOLD);
    const columnHasArt = (x: number) =>
      Array.from({ length: height }, (_, y) => y).some((y) => alpha(x, y) > ALPHA_THRESHOLD);
    expect(
      {
        top: rowHasArt(0),
        bottom: rowHasArt(height - 1),
        left: columnHasArt(0),
        right: columnHasArt(width - 1)
      },
      'artwork reaches every edge (no transparent margin)'
    ).toEqual({ top: true, bottom: true, left: true, right: true });
  });
});
