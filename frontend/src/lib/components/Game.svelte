<script lang="ts">
	import Cover from '#lib/components/Cover.svelte';
	import { coverUrl, type CompanyRoles, type GameSummary } from '#lib/api.ts';

	let { game, roles }: { game: GameSummary; roles?: CompanyRoles } = $props();

	let src = $derived(coverUrl(game.cover));

	// What the company did on this game (company page only); empty when no role is set.
	let involvement = $derived(
		roles
			? [
					roles.developer && 'Developer',
					roles.publisher && 'Publisher',
					roles.porting && 'Porting',
					roles.supporting && 'Supporting'
				]
					.filter(Boolean)
					.join(', ')
			: ''
	);
</script>

<a href="/games/{game.slug}" class="group block">
	<figure class="flex flex-col gap-2">
		<Cover {src} name={game.name} lazy />
		<figcaption>
			<span class="text-base font-medium group-hover:underline">{game.name}</span>
			{#if involvement}<span class="block text-sm text-neutral-400">{involvement}</span>{/if}
		</figcaption>
	</figure>
</a>
