<script lang="ts">
	import Review from '#lib/components/Review.svelte';
	import ReviewForm from '#lib/components/ReviewForm.svelte';
	import Carousel from '#lib/components/Carousel.svelte';
	import Cover from '#lib/components/Cover.svelte';
	import { coverUrl, imageUrl, type Image, type InvolvedCompany } from '#lib/api.ts';
	import type { PageProps } from './$types';

	let { data, form }: PageProps = $props();
	let game = $derived(data.game);

	let cover = $derived(coverUrl(game.cover, 't_cover_big_2x'));

	const dateFormat = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium', timeZone: 'UTC' });

	function roles(c: InvolvedCompany): string {
		return [
			c.developer && 'Developer',
			c.publisher && 'Publisher',
			c.porting && 'Porting',
			c.supporting && 'Supporting'
		]
			.filter(Boolean)
			.join(', ');
	}

	let screenshots = $derived(
		game.screenshots
			.filter((i) => i.imageId)
			.map((i, n) => ({
				src: imageUrl(i.imageId!, 't_screenshot_big'),
				alt: `${game.name} screenshot ${n + 1}`
			}))
	);

	// Artworks grouped by their type, in the order the types first appear. No type becomes "Other".
	let artworkGroups = $derived.by(() => {
		const groups = new Map<string, Image[]>();
		for (const artwork of game.artworks) {
			if (!artwork.imageId) continue;
			const type = artwork.imageType?.name ?? 'Other';
			groups.set(type, [...(groups.get(type) ?? []), artwork]);
		}
		return [...groups].map(([type, images]) => ({ type, images }));
	});

	// Tabs below the screenshots. Storyline and artworks only exist when the game has them.
	type TabId = 'about' | 'storyline' | 'artworks';
	let tabs = $derived([
		{ id: 'about' as const, label: 'About' },
		...(game.storyline ? [{ id: 'storyline' as const, label: 'Storyline' }] : []),
		...(artworkGroups.length > 0 ? [{ id: 'artworks' as const, label: 'Artworks' }] : [])
	]);
	// The choice belongs to one game: another game (same page, new data) starts on About.
	let chosen: { gameId: number; tab: TabId } = $state({ gameId: 0, tab: 'about' });
	let tab = $derived(
		chosen.gameId === game.id && tabs.some((t) => t.id === chosen.tab) ? chosen.tab : 'about'
	);

	// Main roles first, then by name.
	let companies = $derived(
		game.involvedCompanies
			.filter((c) => c.company)
			.toSorted((a, b) => {
				const rank = (c: InvolvedCompany) => (c.developer ? 0 : c.publisher ? 1 : 2);
				return rank(a) - rank(b) || a.company!.name.localeCompare(b.company!.name);
			})
	);
</script>

<svelte:head>
	<title>{game.name} · unplayd</title>
</svelte:head>

<main class="mx-auto grid max-w-7xl gap-8 p-6 md:grid-cols-[16rem_1fr_16rem]">
	<!-- Left: cover, name, companies -->
	<section
		class="flex flex-col gap-4 md:sticky md:top-24 md:-m-4 md:max-h-[calc(100vh-7rem)] md:self-start md:overflow-y-auto md:p-4"
	>
		<Cover src={cover} name={game.name} />
		<h1 class="font-display text-2xl font-bold">{game.name}</h1>

		{#if companies.length > 0}
			<div>
				<h2 class="font-display mb-2 text-sm font-semibold uppercase tracking-wide text-neutral-400">Companies</h2>
				<ul class="flex flex-col gap-2 text-sm">
					{#each companies as c (c.id)}
						<li>
							{#if c.company}
								<a href="/companies/{c.company.id}" class="font-medium hover:underline">{c.company.name}</a>
							{/if}
							{#if roles(c)}<span class="block text-neutral-400">{roles(c)}</span>{/if}
						</li>
					{/each}
				</ul>
			</div>
		{/if}
	</section>

	<!-- Middle: screenshots, tabs (about, storyline, artworks), then the review form and reviews -->
	<section class="flex min-w-0 flex-col gap-6">
		{#if screenshots.length > 0}
			<div>
				<h2 class="font-display mb-2 text-lg font-semibold">Screenshots</h2>
				<Carousel slides={screenshots} label="Screenshots" />
			</div>
		{/if}

		<div>
			<div role="tablist" aria-label="Game information" class="flex border-b border-neutral-800">
				{#each tabs as t (t.id)}
					<button
						type="button"
						role="tab"
						id="tab-{t.id}"
						aria-selected={tab === t.id}
						aria-controls="panel-{t.id}"
						onclick={() => (chosen = { gameId: game.id, tab: t.id })}
						class="-mb-px border-b-2 px-5 py-2 text-sm font-medium {tab === t.id
							? 'border-white text-white'
							: 'border-transparent text-neutral-400 hover:text-white'}"
					>
						{t.label}
					</button>
				{/each}
			</div>
		</div>

		{#if tab === 'about'}
			<div
				role="tabpanel"
				id="panel-about"
				aria-labelledby="tab-about"
				class="flex flex-col gap-6"
			>
				{#if game.summary}
					<div>
						<h2 class="font-display mb-2 text-lg font-semibold">Summary</h2>
						<p class="whitespace-pre-line">{game.summary}</p>
					</div>
				{/if}

				{#if game.alternativeNames.length > 0}
					<div>
						<h2 class="font-display mb-2 text-lg font-semibold">Also known as</h2>
						<p class="text-sm text-neutral-300">
							{[...new Set(game.alternativeNames.map((n) => n.name))].join(' · ')}
						</p>
					</div>
				{/if}
			</div>
		{:else if tab === 'storyline'}
			<div role="tabpanel" id="panel-storyline" aria-labelledby="tab-storyline">
				<p class="whitespace-pre-line">{game.storyline}</p>
			</div>
		{:else}
			<div
				role="tabpanel"
				id="panel-artworks"
				aria-labelledby="tab-artworks"
				class="flex flex-col gap-6"
			>
				{#each artworkGroups as group (group.type)}
					<section>
						<h2 class="font-display mb-2 text-lg font-semibold">{group.type}</h2>
						<ul class="columns-2 gap-3 lg:columns-3">
							{#each group.images as artwork, n (artwork.id)}
								<li class="mb-3 break-inside-avoid">
									<a
										href={imageUrl(artwork.imageId!, 't_1080p')}
										target="_blank"
										rel="noopener noreferrer"
										class="block overflow-hidden rounded-lg bg-neutral-800"
									>
										<img
											src={imageUrl(artwork.imageId!, 't_720p')}
											width={artwork.width ?? undefined}
											height={artwork.height ?? undefined}
											alt="{game.name} {group.type.toLowerCase()} {n + 1}"
											loading="lazy"
											class="h-auto w-full transition hover:opacity-90"
										/>
									</a>
								</li>
							{/each}
						</ul>
					</section>
				{/each}
			</div>
		{/if}

		{#if data.user}
			<ReviewForm
				gameId={game.id}
				error={form && 'error' in form ? form.error : null}
				posted={!!form && 'posted' in form}
			/>
		{:else}
			<section aria-labelledby="write-review">
				<h2 id="write-review" class="font-display mb-3 text-lg font-semibold">Write a review</h2>
				<p class="rounded-lg bg-neutral-900 p-4 text-sm text-neutral-300">
					Want to review {game.name}?
					<a href="/login" class="font-medium text-white underline">Make an account or log in</a>
					to share your rating and thoughts.
				</p>
			</section>
		{/if}

		{#if data.reviews.length > 0}
			<section id="reviews" aria-labelledby="reviews-heading">
				<h2 id="reviews-heading" class="font-display mb-4 text-lg font-semibold">
					Reviews ({data.reviewCount})
				</h2>
				<ul class="flex flex-col gap-3">
					{#each data.reviews as review (review.id)}
						<li><Review {review} currentUserId={data.user?.id} /></li>
					{/each}
				</ul>
				{#if data.moreReviews}
					<a
						href="?reviews={data.moreReviews}#reviews"
						data-sveltekit-noscroll
						class="mt-2 inline-block text-sm font-medium underline">Show more reviews</a
					>
				{/if}
			</section>
		{/if}
	</section>

	<!-- Right: facts -->
	<aside class="flex flex-col gap-6 text-sm">
		<div class="flex flex-col gap-4">
			<div>
				<h2 class="font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400">Reviews</h2>
				<div>{data.reviewCount}</div>
			</div>
			{#if game.type?.name}
				<div>
					<h2 class="font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400">Type</h2>
					<div>{game.type.name}</div>
				</div>
			{/if}
			{#if game.status?.name}
				<div>
					<h2 class="font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400">Status</h2>
					<div>{game.status.name}</div>
				</div>
			{/if}
		</div>

		{#if game.genres.length > 0}
			<div>
				<h2 class="font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400">Genres</h2>
				<ul class="flex flex-wrap gap-2">
					{#each game.genres as genre (genre.id)}
						<li>
							<a
								href="/games?genre={genre.id}"
								class="block rounded-full bg-neutral-900 px-3 py-1 text-xs font-medium hover:bg-neutral-800"
								>{genre.name}</a
							>
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		{#if game.platforms.length > 0}
			<div>
				<h2 class="font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400">Platforms</h2>
				<ul class="flex flex-col gap-1">
					{#each game.platforms as platform (platform.id)}
						<li><a href="/games?platform={platform.id}" class="hover:underline">{platform.name}</a></li>
					{/each}
				</ul>
			</div>
		{/if}

		{#if game.releaseDates.length > 0}
			<div>
				<h2 class="font-display mb-2 font-semibold uppercase tracking-wide text-neutral-400">Release dates</h2>
				<ul class="flex flex-col gap-2">
					{#each game.releaseDates as release (release.id)}
						<li>
							<span class="font-medium">{dateFormat.format(new Date(release.date))}</span>
							<span class="block text-neutral-400">
								{[release.platform?.name, release.region?.name, release.status?.name]
									.filter(Boolean)
									.join(' · ')}
							</span>
						</li>
					{/each}
				</ul>
			</div>
		{/if}
	</aside>

</main>
