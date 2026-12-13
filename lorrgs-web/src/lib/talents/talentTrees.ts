import { get } from '../common/http/apiClient';
import type { TalentTree } from '../models/TalentTree';

const trees = new Map<string, Promise<TalentTree | null>>();

/** Editions whose logs name talents by the trees' entry ids. */
export function editionHasTalents(edition: string | null | undefined): boolean {
  return ['retail', 'forever'].includes(
    String(edition ?? '')
      .trim()
      .toLowerCase()
  );
}

/**
 * A spec's talent tree in the edition, fetched once per edition and spec; null when there is none. The spec is the
 * tree's own spec id (as a breakdown's talentSpecId gives it) or a spec slug such as "marksmanship-hunter", which the
 * API resolves through the edition's game data: ranking and log spec ids are not the trees' ids.
 */
export function loadTalentTree(edition: string, spec: number | string): Promise<TalentTree | null> {
  const normalized = edition.trim().toLowerCase();
  const bySlug = typeof spec === 'string';
  if (!editionHasTalents(edition) || (bySlug ? !spec.trim() : !(spec > 0)))
    return Promise.resolve(null);
  const key = `${normalized}:${spec}`;
  let pending = trees.get(key);
  if (!pending) {
    const params = new URLSearchParams({ edition: normalized });
    params.set(bySlug ? 'spec' : 'specId', String(spec).trim());
    pending = get<TalentTree>(`/worlddata/talent-tree?${params}`).catch(() => {
      trees.delete(key);
      return null;
    });
    trees.set(key, pending);
  }
  return pending;
}

/** Forgets loaded trees (for tests). */
export function clearTalentTrees() {
  trees.clear();
}
