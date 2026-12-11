/**
 * URL of a file in `public/`, under the app's base path. Vite rewrites asset paths in markup and CSS,
 * but not paths built in code, so a hard-coded "/images/..." breaks when the app is served from a
 * sub-path such as GitHub Pages (`/lorrgs-net/`).
 */
export function assetUrl(path: string, base: string = import.meta.env.BASE_URL): string {
  return `${base.replace(/\/+$/, '')}/${path.replace(/^\/+/, '')}`;
}
