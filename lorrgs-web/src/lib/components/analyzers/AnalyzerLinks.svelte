<script lang="ts">
  import { analyzerLinks, type AnalyzedFight } from '../../analyzerLinks';
  import AnalyzerIcon from './AnalyzerIcon.svelte';

  interface Props {
    fight: AnalyzedFight;
    edition: string;
  }

  let { fight, edition }: Props = $props();
  const links = $derived(analyzerLinks(fight, edition));
</script>

{#if links.length}
  <nav class="analyzer-links" aria-label="Open this fight on">
    <span class="label">Open on</span>
    {#each links as link (link.site)}
      <a href={link.url} target="_blank" rel="noopener noreferrer">
        <AnalyzerIcon site={link.site} />
        <span>{link.name}</span>
      </a>
    {/each}
  </nav>
{/if}

<style>
  .analyzer-links {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px 14px;
    font-size: 0.85rem;
  }

  .label {
    color: var(--subtitle-color, #523e7f);
  }

  a {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    text-decoration: none;
  }

  a:hover span,
  a:focus-visible span {
    text-decoration: underline;
  }
</style>
