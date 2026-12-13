<script lang="ts">
  import { fightPercent, formatClock } from '../../breakdownUtils';
  import type { PlayerBreakdown } from '../../models/PlayerBreakdown';
  import { spellIconUrl } from '../../timelineUtils';

  interface Props {
    breakdown: PlayerBreakdown;
    duration: number;
  }

  let { breakdown, duration }: Props = $props();

  const ZOOMS = [1, 2, 4, 8];
  let zoom = $state(1);

  interface Lane {
    key: string;
    name: string;
    icon: string | null;
    group: string;
    marks: { left: number; width: number; title: string }[];
  }

  const lanes = $derived.by(() => {
    const cooldownNames = new Set(breakdown.cooldowns.map((cooldown) => cooldown.ability));
    const castLanes: Lane[] = breakdown.abilities
      .filter((ability) => ability.casts > 0)
      .sort(
        (left, right) =>
          Number(cooldownNames.has(right.ability)) - Number(cooldownNames.has(left.ability)) ||
          right.casts - left.casts
      )
      .map((ability) => {
        const ids = new Set(ability.spellIds);
        return {
          key: `cast-${ability.ability}`,
          name: ability.ability,
          icon: ability.icon,
          group: cooldownNames.has(ability.ability) ? 'Cooldowns' : 'Rotation',
          marks: breakdown.casts
            .filter((cast) => ids.has(cast.spellId))
            .map((cast) => {
              const start = cast.seconds - (cast.castSeconds ?? 0);
              return {
                left: fightPercent(start, duration),
                width: fightPercent(cast.castSeconds ?? 0, duration),
                title: `${ability.ability} at ${formatClock(cast.seconds)}${
                  cast.castSeconds ? ` (${cast.castSeconds.toFixed(1)} s cast)` : ''
                }`
              };
            })
        };
      });
    const buffLanes: Lane[] = breakdown.buffs
      .filter((buff) => buff.category === 'Cooldown' || buff.category === 'Proc')
      .slice(0, 12)
      .map((buff) => ({
        key: `buff-${buff.spellId}`,
        name: buff.ability,
        icon: buff.icon,
        group: buff.category === 'Cooldown' ? 'Buff windows' : 'Procs',
        marks: buff.windows.map((window) => ({
          left: fightPercent(window.start, duration),
          width: fightPercent(window.end - window.start, duration),
          title: `${buff.ability} ${formatClock(window.start)} to ${formatClock(window.end)}`
        }))
      }));
    const all = [...castLanes, ...buffLanes];
    return ['Cooldowns', 'Buff windows', 'Procs', 'Rotation']
      .map((group) => ({ group, lanes: all.filter((lane) => lane.group === group) }))
      .filter((group) => group.lanes.length > 0);
  });

  const minutes = $derived(
    Array.from({ length: Math.floor(duration / 60) + 1 }, (_, index) => index * 60)
  );
</script>

<div class="timeline-tools" role="group" aria-label="Timeline zoom">
  <span>Zoom</span>
  {#each ZOOMS as level (level)}
    <button
      type="button"
      class={['zoom', { active: zoom === level }]}
      aria-pressed={zoom === level}
      onclick={() => (zoom = level)}
    >
      {level}×
    </button>
  {/each}
</div>

<div class="timeline">
  <div class="names">
    <div class="axis-spacer"></div>
    {#each lanes as group (group.group)}
      <div class="group">{group.group}</div>
      {#each group.lanes as lane (lane.key)}
        <div class="name" title={lane.name}>
          {#if spellIconUrl(lane.icon)}<img src={spellIconUrl(lane.icon)} alt="" />{:else}<i
            ></i>{/if}
          <span>{lane.name}</span>
        </div>
      {/each}
    {/each}
  </div>
  <div class="scroller">
    <div class="tracks" style:width={`${zoom * 100}%`}>
      <div class="axis">
        {#each minutes as minute (minute)}
          <span style:left={`${fightPercent(minute, duration)}%`}>{formatClock(minute)}</span>
        {/each}
      </div>
      {#each lanes as group (group.group)}
        <div class="group" aria-hidden="true"></div>
        {#each group.lanes as lane (lane.key)}
          <div class={['track', `track-${group.group.replace(' ', '-').toLowerCase()}`]}>
            {#each lane.marks as mark, index (index)}
              <span
                class="mark"
                style:left={`${mark.left}%`}
                style:width={mark.width > 0 ? `${mark.width}%` : undefined}
                title={mark.title}
              ></span>
            {/each}
          </div>
        {/each}
      {/each}
    </div>
  </div>
</div>

<style>
  .timeline-tools {
    display: flex;
    align-items: center;
    gap: 6px;
    margin-bottom: 10px;
    color: var(--bd-ink-soft);
  }

  .zoom {
    min-width: 44px;
    min-height: 32px;
    border: 1px solid var(--bd-line);
    border-radius: 6px;
    background: var(--bd-panel);
    color: var(--bd-ink);
    cursor: pointer;
  }

  .zoom.active {
    border-color: var(--bd-series);
    color: var(--bd-ink-strong);
    font-weight: 700;
  }

  .timeline {
    display: grid;
    grid-template-columns: minmax(120px, 210px) minmax(0, 1fr);
    gap: 10px;
  }

  .scroller {
    overflow-x: auto;
  }

  .axis,
  .axis-spacer {
    position: relative;
    height: 20px;
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
  }

  .axis span {
    position: absolute;
    transform: translateX(-50%);
    white-space: nowrap;
  }

  .name,
  .track {
    height: 24px;
    margin-bottom: 4px;
  }

  .name {
    display: grid;
    grid-template-columns: 20px minmax(0, 1fr);
    grid-template-rows: auto;
    align-items: center;
    column-gap: 6px;
    font-size: 0.85rem;
    overflow: hidden;
  }

  .name img {
    width: 20px;
    height: 20px;
    border-radius: 3px;
  }

  .name span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  .group {
    height: 22px;
    margin-top: 6px;
    font-size: 0.8rem;
    font-weight: 700;
    color: var(--bd-ink-soft);
  }

  .track {
    position: relative;
    background: var(--bd-panel);
    border-radius: 4px;
  }

  .mark {
    position: absolute;
    top: 4px;
    bottom: 4px;
    min-width: 3px;
    margin-left: -1px;
    border-radius: 2px;
    background: var(--bd-series);
  }

  .track-cooldowns .mark {
    background: var(--bd-cooldown);
  }

  .track-buff-windows .mark {
    background: var(--bd-cooldown);
    opacity: 0.55;
  }

  .track-procs .mark {
    background: var(--bd-external);
    opacity: 0.7;
  }
</style>
