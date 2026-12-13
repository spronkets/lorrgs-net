import type { RaidBossOption } from './RaidBossOption';

export type RaidInstance = {
  raidSize?: string | null;
  zoneId: number;
  slug: string;
  name: string;
  edition: string;
  phase: number;
  bosses?: RaidBossOption[];
  isAvailable: boolean;
  /** The zone's own difficulties (a Mythic+ season's dungeons); absent for the edition's. */
  difficulties?: { id: number; name: string }[] | null;
};
