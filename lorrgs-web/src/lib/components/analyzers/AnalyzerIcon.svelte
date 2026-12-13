<script lang="ts">
  import type { AnalyzerSite } from '../../analyzerLinks';

  interface Props {
    site: AnalyzerSite;
    size?: number;
  }

  let { site, size = 18 }: Props = $props();
  const gradient = $props.id();
</script>

{#if site === 'lorrgs'}
  <svg width={size} height={size} viewBox="0 0 200 200" aria-hidden="true">
    <rect
      x="4"
      y="4"
      width="192"
      height="192"
      rx="24"
      fill="#1b1d21"
      stroke="#9aa0a6"
      stroke-width="8"
    />
    <path
      fill="#fff"
      d="m41 33 15-19 15 19H61v134h78v-10l20 15-20 15v-10H51V33H41zm30-20h33v116h55v28h-8v-20H96V21H71v-8z"
    />
  </svg>
{:else if site === 'wowanalyzer'}
  <svg width={size} height={size} viewBox="0 0 100 100" aria-hidden="true">
    <path
      fill-rule="evenodd"
      clip-rule="evenodd"
      d="M11.4842 102.243L1.02185 84.2455L49.9996 -7.62939e-06L98.9777 84.2461L88.5199 102.236L87.2159 99.9931H62.5V81.9943H76.7519L50.0041 35.986L23.2562 81.9943H37.5V99.9931H12.7923L11.4842 102.243ZM106.771 99.9931H106.809V99.9271L106.771 99.9931Z"
      fill="var(--main, #FAB700)"
    />
    <path
      d="M12.7883 100H86L85.9971 99.9931H62.5V81.9943H76.7519L50.0041 35.986L23.2562 81.9943H37.5V99.9931H12.7923L12.7883 100Z"
      fill="var(--arrow, transparent)"
    />
  </svg>
{:else if site === 'wipefest'}
  <svg width={size} height={size} viewBox="0 0 100 100" aria-hidden="true">
    <defs>
      <linearGradient id={gradient} x1="0" y1="0" x2="1" y2="1">
        <stop offset="0" stop-color="#34ade2" />
        <stop offset="1" stop-color="#1e78be" />
      </linearGradient>
    </defs>
    <circle cx="50" cy="50" r="48" fill={`url(#${gradient})`} />
    <path
      d="M16 30h9l5 30 6-30h8l6 30 5-30h9l-10 42h-9l-5-26-5 26h-9zM64 30h22v8H73v9h11v8H73v17h-9z"
      fill="#f2f9fc"
    />
  </svg>
{:else if site === 'parseforge'}
  <svg width={size} height={size} viewBox="0 0 100 100" aria-hidden="true">
    <defs>
      <linearGradient id={gradient} x1="0" y1="0" x2="1" y2="1">
        <stop offset="0" stop-color="#ffb404" />
        <stop offset="1" stop-color="#f6911c" />
      </linearGradient>
    </defs>
    <rect width="100" height="100" rx="22" fill={`url(#${gradient})`} />
    <g transform="rotate(45 50 50)" fill="#000">
      <path d="M26 22h40l8 6v8H60l-6 4H38l-6-4h-6z" />
      <rect x="44" y="38" width="12" height="44" rx="5" />
    </g>
  </svg>
{:else}
  <svg width={size} height={size} viewBox="0 0 100 100" aria-hidden="true">
    <circle cx="50" cy="50" r="47" fill="#0c1526" stroke="#cacbcd" stroke-width="6" />
    <circle cx="50" cy="50" r="33" fill="none" stroke="#7a7c7f" stroke-width="3" />
    <path
      d="M18 54h14l6-16 8 30 8-40 7 34 5-8h16"
      fill="none"
      stroke="#eff0f1"
      stroke-width="6"
      stroke-linejoin="round"
      stroke-linecap="round"
    />
  </svg>
{/if}
