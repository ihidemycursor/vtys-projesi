<script lang="ts">
	import Game from '#lib/components/Game.svelte';
	import GameFilters from '#lib/components/GameFilters.svelte';
	import Pagination from '#lib/components/Pagination.svelte';
	import type { PageProps } from './$types';

	let { data }: PageProps = $props();

	// Page links keep the search, sort and filters; the page number is the only thing that changes.
	function pageHref(page: number): string {
		const { q, sort, order, genre, platform } = data.query;
		const params = new URLSearchParams();
		if (q) params.set('q', q);
		if (sort !== 'release') params.set('sort', sort);
		if (order !== 'desc') params.set('order', order);
		if (genre) params.set('genre', String(genre));
		if (platform) params.set('platform', String(platform));
		if (page > 1) params.set('page', String(page));
		const query = params.toString();
		return query ? `/games?${query}` : '/games';
	}
</script>

<svelte:head>
	<title>Games · unplayd</title>
</svelte:head>

<main class="mx-auto grid max-w-7xl gap-8 p-6 md:grid-cols-[16rem_1fr]">
	<aside class="md:sticky md:top-24 md:self-start">
		<GameFilters query={data.query} filters={data.filters} />
	</aside>

	<section class="min-w-0">
		<div class="mb-6 flex items-baseline justify-between gap-4">
			<h1 class="font-display text-2xl font-bold">Games</h1>
			<p class="text-sm text-neutral-400">{data.list.total} {data.list.total === 1 ? 'game' : 'games'}</p>
		</div>

		{#if data.list.games.length === 0}
			<p class="text-neutral-400">No games match your search.</p>
		{:else}
			<div class="grid grid-cols-2 gap-6 sm:grid-cols-3 xl:grid-cols-4">
				{#each data.list.games as game (game.id)}
					<Game {game} />
				{/each}
			</div>
			<Pagination page={data.page} totalPages={data.totalPages} href={pageHref} />
		{/if}
	</section>
</main>
