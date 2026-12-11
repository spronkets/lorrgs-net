export type RaidDifficulty = {
  id: number;
  name: string;
};

export type RaidEdition = {
  slug: string;
  /** Display name; also the `edition` query parameter value. */
  name: string;
  /** Edition slug expected by world-data, rankings and timeline endpoints. */
  apiSlug: string;
  /** Icon file name under /images/wow/editions/. */
  icon: string;
  order: number;
  activePhase: number;
  /** Playable class ids; empty means every class. */
  classIds: number[];
  difficulties: RaidDifficulty[];
  defaultDifficultyId: number;
};
