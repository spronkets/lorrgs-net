/** The rotation analyzer's player breakdown, as the API returns it. Times are seconds into the fight. */
export interface PlayerBreakdown {
  character: CharacterBreakdown | null;
  activity: ActivitySummary;
  abilities: AbilityBreakdown[];
  resources: ResourceBreakdown[];
  cooldowns: CooldownUsage[];
  buffs: BuffUptime[];
  consumables: ConsumableBreakdown;
  throughput: ThroughputBucket[];
  casts: CastMark[];
  survival?: SurvivalBreakdown | null;
  raidAudit?: RaidAuditRow[];
  raidMechanics?: RaidMechanics | null;
}

export interface ActivitySummary {
  casts: number;
  castsPerMinute: number;
  activeTimePercent: number;
  downtimeSeconds: number;
}

export interface AbilityBreakdown {
  ability: string;
  spellIds: number[];
  icon: string | null;
  casts: number;
  castsPerMinute: number;
  medianGapSeconds: number | null;
  amount: number;
  sharePercent: number;
  hits: number;
  critPercent: number | null;
  averageHit: number | null;
}

export interface ResourceBreakdown {
  type: number;
  name: string;
  max: number;
  start: number;
  lowest: number;
  ending: number;
  spent: number;
  gained: number;
  wasted: number;
  samples: { seconds: number; amount: number }[];
  spentByAbility: { ability: string; spellId: number; casts: number; total: number }[];
  gainsBySource: {
    ability: string;
    spellId: number;
    count: number;
    total: number;
    wasted: number;
  }[];
}

export type CooldownCategory = 'Cooldown' | 'Movement' | 'Consumable';
export type BuffCategory = 'Cooldown' | 'Proc' | 'External' | 'Consumable';

export interface CooldownUsage {
  ability: string;
  spellId: number;
  icon: string | null;
  category: CooldownCategory;
  useSeconds: number[];
  shortestGapSeconds: number | null;
  /** Seconds, from the game data; null when it doesn't define the spell (never guessed). */
  cooldownSeconds: number | null;
  /** Only for cooldowns the game data defines; null for movement and consumables. */
  possibleUses: number | null;
  /** For movement abilities: the encounter mechanics that hit within 10 seconds of each use. */
  nearbyMechanics: NearbyMechanic[];
}

export interface NearbyMechanic {
  useSeconds: number;
  ability: string;
  seconds: number;
}

export interface TimeWindow {
  start: number;
  end: number;
}

export interface BuffUptime {
  ability: string;
  spellId: number;
  icon: string | null;
  category: BuffCategory;
  uptimePercent: number;
  applications: number;
  windows: TimeWindow[];
}

export interface ConsumableUse {
  ability: string;
  spellId: number;
  icon: string | null;
  category: string;
  /** The item behind a potion or rune spell ("Major Mana Potion" for Restore Mana), when known. */
  item?: string | null;
  useSeconds: number[];
}

export interface WeaponEnhancement {
  slotName: string;
  enchantId: number;
  /** The enchant's name ("Lesser Mana Oil"), when it could be looked up. */
  name?: string | null;
  /** The oil or stone's icon, when the enchant is a known one. */
  icon?: string | null;
}

export interface ConsumableBreakdown {
  prepull: ConsumableUse[];
  inFight: ConsumableUse[];
  weaponEnhancements: WeaponEnhancement[];
  missing: string[];
  /** Potions at the pull and during the fight. */
  potionsUsed: number;
  /** Most potions the shared cooldown allows; only known for retail. */
  potionsPossible: number | null;
}

export interface ThroughputBucket {
  startSeconds: number;
  amount: number;
  perSecond: number;
}

export interface CastMark {
  seconds: number;
  spellId: number;
  castSeconds: number | null;
}

export interface GearItem {
  slot: number;
  slotName: string;
  itemId: number;
  /** The item's name, when it could be looked up (logs give only the id). */
  name?: string | null;
  itemLevel: number;
  quality: number;
  icon: string | null;
  permanentEnchant: number | null;
  temporaryEnchant: number | null;
  permanentEnchantName?: string | null;
  temporaryEnchantName?: string | null;
  gems: { id: number; itemLevel: number; icon: string | null }[];
  /** The item's gem sockets, when known (editions with gems). */
  sockets?: number | null;
  emptySockets?: number | null;
  enchantable: boolean;
  missingEnchant: boolean;
}

export interface AuraInfo {
  spellId: number;
  name: string;
  icon: string | null;
}

export interface CharacterBreakdown {
  expansion: string | null;
  averageItemLevel: number;
  gear: GearItem[];
  missingEnchantSlots: string[];
  /** Slots with empty sockets; null when the edition has no gems or sockets are unknown. */
  emptySocketSlots?: string[] | null;
  stats: { name: string; value: number }[];
  talents: AuraInfo[];
  raidBuffs: AuraInfo[];
  /** The spec id the log gives, for the talent tree. */
  specId?: number | null;
  /** The spec id of the player's talent tree in the log's edition, worked out from their talents. */
  talentSpecId?: number | null;
  /** The player's spec ("Beast Mastery"), from their talents or Warcraft Logs. */
  specName?: string | null;
  /** Known only from a racial ability cast in the fight (raceAbility). */
  race?: string | null;
  raceAbility?: string | null;
  faction?: 'Alliance' | 'Horde' | null;
  /** "racial", "character" (their Warcraft Logs character) or "guild" (the log's guild). */
  factionSource?: 'racial' | 'character' | 'guild' | null;
  /** The race's racial traits (Forever), or the racials cast; empty when the race isn't known. */
  racialTraits?: RacialTrait[];
  /** Talent tree choices: node entry id to rank (Retail and WoW Forever). */
  talentTree?: Record<string, number>;
}

/** Damage taken from one ability; rule is "avoidable", "avoidable-unless-role" or "soak" when the encounter has one. */
export interface DamageTakenRow {
  ability: string;
  spellId: number;
  source: string;
  hits: number;
  amount: number;
  absorbed: number;
  rule: 'avoidable' | 'avoidable-unless-role' | 'soak' | null;
  tip: string | null;
}

export interface RecapEvent {
  seconds: number;
  kind: 'damage' | 'heal';
  ability: string;
  source: string | null;
  amount: number;
  healthPercent: number | null;
}

export interface DeathRecap {
  seconds: number;
  killingAbility: string | null;
  killer: string | null;
  events: RecapEvent[];
  defensivesAvailable: string[];
  externalsActive: string[];
}

export interface DefensiveUse {
  seconds: number;
  spellId: number;
  ability: string;
}

export interface ExternalUse extends DefensiveUse {
  player: string;
}

export interface HealingItemUse extends DefensiveUse {
  kind: string;
  healed: number;
  healthPercentBefore: number | null;
}

export interface SurvivalBreakdown {
  /** Whether the encounter has avoidable or soak rules. */
  encounterRules?: boolean;
  damageTaken: number;
  healingReceived: number;
  damageTakenByAbility: DamageTakenRow[];
  avoidableHits: number;
  avoidableDamage: number;
  damageTakenForOthers: number;
  deaths: DeathRecap[];
  defensives: DefensiveUse[];
  externalsGiven: ExternalUse[];
  externalsReceived: ExternalUse[];
  healingItems: HealingItemUse[];
}

/** One raid member's preparation at the pull. */
export interface RaidAuditRow {
  sourceId: number;
  name: string;
  className: string | null;
  averageItemLevel: number;
  missingEnchantSlots: string[];
  /** Null where weapon oils and stones aren't checked. */
  missingWeaponEnhancements: string[] | null;
  gems?: number;
  /** Slots with empty sockets; null when not checked. */
  emptySocketSlots?: string[] | null;
  flasks: string[];
  elixirs: string[];
  food: string[];
  scrolls: string[];
  runes: string[];
  raidBuffs: number;
}

export interface RaidRuleHit {
  seconds: number;
  player: string;
  className: string | null;
  amount: number;
}

export interface RaidRuleSummary {
  kind: 'avoidable' | 'avoidable-unless-role' | 'soak';
  ability: string;
  role: string | null;
  tip: string | null;
  hits: RaidRuleHit[];
}

export interface RaidDeath {
  seconds: number;
  player: string;
  className: string | null;
  killingAbility: string | null;
}

export interface RaidConsumableUse {
  seconds: number;
  player: string;
  className: string | null;
  ability: string;
  kind: string;
}

/** The raid view: rule hits, deaths, potions and healthstones, in seconds from the pull. */
export interface RaidMechanics {
  rules: RaidRuleSummary[];
  deaths: RaidDeath[];
  consumables: RaidConsumableUse[];
  tanks: string[];
}

/** A racial trait as Wowhead describes it, and how often the player cast it in the fight. */
export interface RacialTrait {
  spellId: number;
  name: string;
  icon: string | null;
  description: string | null;
  cooldown: string | null;
  casts: number;
}
