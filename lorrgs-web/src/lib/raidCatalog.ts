import type { RaidInstance } from './models/RaidInstance';
import type { RaidPhaseGroup } from './models/RaidPhaseGroup';
import type { RaidCatalog } from './models/RaidCatalog';
import type { RaidEdition } from './models/RaidEdition';
import type { RaidBossOption } from './models/RaidBossOption';
import type { WowClassLike } from './models/WowClassLike';
import type { WowSpecLike } from './models/WowSpecLike';
import { assetUrl } from './assetUrl';

// Edition metadata (order, display names, slugs, classes, difficulties) comes from the
// backend raid catalog. A "version" is an edition's display name, which is also the value
// of the `edition` query parameter.

export type DifficultyOption = { value: number; label: string };

const EDITION_ICON_BASE = assetUrl('images/wow/editions/');
const FALLBACK_EDITION_ICON = `${EDITION_ICON_BASE}classic.png`;

export function getEditions(catalog: RaidCatalog | null | undefined): RaidEdition[] {
  return (catalog?.editions ?? []).slice().sort((left, right) => left.order - right.order);
}

export function getEditionOptions(catalog: RaidCatalog | null | undefined): string[] {
  return getEditions(catalog).map((edition) => edition.name);
}

export function findEdition(
  catalog: RaidCatalog | null | undefined,
  version: string
): RaidEdition | undefined {
  const key = String(version || '')
    .trim()
    .toLowerCase();
  if (!key) return undefined;
  return catalog?.editions?.find((edition) => edition.name.toLowerCase() === key);
}

export function getEditionSlug(catalog: RaidCatalog | null | undefined, version: string): string {
  return findEdition(catalog, version)?.slug || '';
}

export function getApiEditionSlug(
  catalog: RaidCatalog | null | undefined,
  version: string
): string {
  return findEdition(catalog, version)?.apiSlug || '';
}

export function getEditionIconUrl(
  catalog: RaidCatalog | null | undefined,
  version: string
): string {
  const icon = findEdition(catalog, version)?.icon;
  return icon ? `${EDITION_ICON_BASE}${icon}` : FALLBACK_EDITION_ICON;
}

export function getDifficultyOptions(
  catalog: RaidCatalog | null | undefined,
  version: string,
  raid?: RaidInstance | null
): DifficultyOption[] {
  const own = raid?.difficulties?.length ? raid.difficulties : null;
  return (own ?? findEdition(catalog, version)?.difficulties ?? []).map((difficulty) => ({
    value: difficulty.id,
    label: difficulty.name
  }));
}

export function getDefaultDifficultyId(
  catalog: RaidCatalog | null | undefined,
  version: string,
  raid?: RaidInstance | null
): number {
  if (raid?.difficulties?.length) return raid.difficulties[0]!.id;
  const edition = findEdition(catalog, version);
  return edition?.defaultDifficultyId || edition?.difficulties?.[0]?.id || 0;
}

export function getRaidsForEdition(
  catalog: RaidCatalog | null | undefined,
  edition: string
): RaidInstance[] {
  const editionSlug = getEditionSlug(catalog, edition);
  if (!editionSlug) {
    return [];
  }

  const directRaids = catalog?.instances?.[editionSlug];
  if (Array.isArray(directRaids) && directRaids.length > 0) {
    return directRaids;
  }

  return [];
}

export function getRaidBossOptions(raid: RaidInstance | null | undefined): RaidBossOption[] {
  if (!raid) {
    return [];
  }

  if (!Array.isArray(raid.bosses)) {
    return [];
  }

  const seen = new Map<string, number>();

  return raid.bosses.map((boss) => {
    const sourceSlug = String(boss.slug || '')
      .trim()
      .toLowerCase();
    const fallback = slugifyBossName(boss.name);
    const baseSlug = sourceSlug || fallback || 'unknown-boss';

    const currentCount = seen.get(baseSlug) || 0;
    seen.set(baseSlug, currentCount + 1);
    const uniqueSlug = currentCount === 0 ? baseSlug : `${baseSlug}-${currentCount + 1}`;

    return {
      ...boss,
      slug: uniqueSlug
    };
  });
}

export function slugifyBossName(name: string): string {
  return String(name || '')
    .toLowerCase()
    .replace(/['’]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
}

export function groupRaidsByPhase(raids: RaidInstance[] | null | undefined): RaidPhaseGroup[] {
  type RaidGrouping = {
    key: string;
    label: string;
    phase: number | null;
    sortOrder: number;
    raids: RaidInstance[];
  };

  const grouped = new Map<string, RaidGrouping>();

  const knownWorldBossSlugs = new Set([
    'azuregos',
    'lordkazzak',
    'doomwalker',
    'doomlordkazzak',
    'dragonsofnightmare',
    'azuregossod',
    'lordkazzaksod',
    'dragonsofnightmaresod',
    'crystalvale'
  ]);

  const isWorldBossRaid = (raid: RaidInstance): boolean => {
    const slug = (raid.slug || '').toLowerCase();
    const name = (raid.name || '').toLowerCase();
    return (
      knownWorldBossSlugs.has(slug) ||
      slug.includes('world-boss') ||
      slug.includes('worldboss') ||
      name.includes('world boss')
    );
  };

  for (const raid of raids || []) {
    const phase = raid.phase || 0;
    const worldBoss = isWorldBossRaid(raid);

    const fallbackPhase = phase > 0 ? phase : 999;
    const key = worldBoss ? 'world-bosses' : `phase-${fallbackPhase}`;
    const label = worldBoss ? 'World Bosses' : `Phase ${fallbackPhase}`;
    const phaseValue = worldBoss ? null : fallbackPhase;
    const sortOrder = worldBoss ? Number.MAX_SAFE_INTEGER : fallbackPhase;

    if (!grouped.has(key)) {
      grouped.set(key, {
        key,
        label,
        phase: phaseValue,
        sortOrder,
        raids: []
      });
    }

    grouped.get(key)?.raids.push(raid);
  }

  return Array.from(grouped.values())
    .sort(
      (left, right) => left.sortOrder - right.sortOrder || left.label.localeCompare(right.label)
    )
    .map((group) => ({
      key: group.key,
      label: group.label,
      phase: group.phase,
      raids: group.raids.slice().sort((left, right) => left.name.localeCompare(right.name))
    }));
}

export function getAllowedClassIds(
  catalog: RaidCatalog | null | undefined,
  version: string
): number[] {
  return findEdition(catalog, version)?.classIds ?? [];
}

export function getAvailableClassesForVersion(
  classes: WowClassLike[] | null | undefined,
  catalog: RaidCatalog | null | undefined,
  version: string
): WowClassLike[] {
  const allowedClassIds = new Set(getAllowedClassIds(catalog, version));
  if (!allowedClassIds.size) {
    return classes || [];
  }

  return (classes || []).filter((cls) => allowedClassIds.has(cls.id));
}

export function getAvailableSpecsForVersion(
  specs: WowSpecLike[] | null | undefined,
  catalog: RaidCatalog | null | undefined,
  version: string
): WowSpecLike[] {
  const allowedClassIds = new Set(getAllowedClassIds(catalog, version));
  if (!allowedClassIds.size) {
    return specs || [];
  }

  return (specs || []).filter((spec) => allowedClassIds.has(spec.classId));
}
