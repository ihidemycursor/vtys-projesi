<script lang="ts">
	import LoginBanner from '#lib/components/LoginBanner.svelte';
	import Game from '#lib/components/Game.svelte';
	import type { PageProps } from './$types';

	let { data }: PageProps = $props();

	// The grid has 2, 3, 4 and 6 columns. Hide the games that would start a third row.
	function visibility(index: number): string {
		if (index < 4) return '';
		if (index < 6) return 'hidden sm:block';
		if (index < 8) return 'hidden md:block';
		return 'hidden lg:block';
	}
</script>

<svelte:head>
	<title>unplayd</title>
</svelte:head>

<main class="mx-auto max-w-7xl p-6">
	{#if !data.user}
		<div class="mb-6"><LoginBanner /></div>
	{/if}

	<h1 class="font-display mb-6 text-2xl font-bold">Games</h1>

	{#if data.games.length > 0}
		<div class="grid grid-cols-2 gap-6 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-6">
			{#each data.games as game, i (game.id)}
				<div class={visibility(i)}><Game {game} /></div>
			{/each}
		</div>
	{:else}
		<p class="text-neutral-400">No games found.</p>
	{/if}

	<div class="mt-8 flex justify-center">
		<a
			href="/games"
			class="rounded bg-white px-5 py-2 text-sm font-medium text-black hover:bg-neutral-200"
		>
			Browse all games
		</a>
	</div>
</main>
