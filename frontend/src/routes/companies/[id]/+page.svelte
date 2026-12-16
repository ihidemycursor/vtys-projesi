<script lang="ts">
	import { countryName } from '#lib/countries.ts';
	import Game from '#lib/components/Game.svelte';
	import Pagination from '#lib/components/Pagination.svelte';
	import type { PageProps } from './$types';

	let { data }: PageProps = $props();
	let company = $derived(data.company);

	// IGDB only knows the founding year; its date is a placeholder such as 31 December, so show the year.
	const foundedYear = (date: string) => new Date(date).getUTCFullYear();

	let country = $derived(countryName(company.country));
	let pageHref = $derived((page: number) =>
		page === 1 ? `/companies/${company.id}` : `/companies/${company.id}?page=${page}`
	);

	const term = 'font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400';
</script>

<svelte:head>
	<title>{company.name} · unplayd</title>
</svelte:head>

<main class="mx-auto grid max-w-7xl gap-8 p-6 md:grid-cols-[16rem_1fr]">
	<!-- Left: basic info -->
	<section class="flex flex-col gap-4 md:sticky md:top-24 md:self-start">
		<h1 class="font-display text-2xl font-bold">{company.name}</h1>

		<div class="flex flex-col gap-4 text-sm">
			{#if country}
				<div>
					<h2 class={term}>Country</h2>
					<div>{country}</div>
				</div>
			{/if}
			{#if company.startDate}
				<div>
					<h2 class={term}>Founded</h2>
					<div>{foundedYear(company.startDate)}</div>
				</div>
			{/if}
			<div>
				<h2 class={term}>Games</h2>
				<div>{company.games.total}</div>
			</div>
			{#if company.url}
				<div>
					<h2 class={term}>More info</h2>
					<div>
						<a
							href={company.url}
							target="_blank"
							rel="noopener noreferrer"
							class="underline hover:text-white">IGDB</a
						>
					</div>
				</div>
			{/if}
		</div>
	</section>

	<!-- Middle: description and games -->
	<section class="flex min-w-0 flex-col gap-8">
		{#if company.description}
			<div>
				<h2 class="font-display mb-2 text-lg font-semibold">About</h2>
				<p class="whitespace-pre-line">{company.description}</p>
			</div>
		{/if}

		{#if company.games.items.length > 0}
			<div>
				<h2 class="font-display mb-4 text-lg font-semibold">Games ({company.games.total})</h2>
				<div class="grid grid-cols-2 gap-6 sm:grid-cols-3 lg:grid-cols-4">
					{#each company.games.items as game (game.id)}
						<Game {game} roles={game.roles} />
					{/each}
				</div>
				<Pagination page={data.page} totalPages={data.totalPages} href={pageHref} />
			</div>
		{/if}
	</section>
</main>
