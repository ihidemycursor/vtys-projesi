<script lang="ts">
	import { enhance } from '$app/forms';
	import { PUBLIC_API_BASE_URL } from '$app/env/public';
	import Avatar from '#lib/components/Avatar.svelte';
	import Stars from '#lib/components/Stars.svelte';
	import { coverUrl, uploadUrl, type Cover, type Review } from '#lib/api.ts';

	let {
		review,
		currentUserId = null,
		game = null
	}: {
		review: Review;
		currentUserId?: number | null;
		/** Set on a profile page: the header then shows the game instead of the author. */
		game?: { name: string; slug: string | null; cover: Cover | null } | null;
	} = $props();

	let icon = $derived(review.author.icon ? uploadUrl(PUBLIC_API_BASE_URL, review.author.icon.url) : null);
	let gameCover = $derived(game ? coverUrl(game.cover, 't_cover_small') : null);

	let deleting = $state(false);

	// Times are shown in UTC: the server renders the page and does not know the visitor's time zone.
	const dateFormat = new Intl.DateTimeFormat('en-GB', {
		day: 'numeric',
		month: 'short',
		year: 'numeric',
		hour: '2-digit',
		minute: '2-digit',
		timeZone: 'UTC',
		timeZoneName: 'short'
	});
</script>

<article class="flex flex-col gap-3 rounded-2xl bg-white/10 p-5">
	<header class="flex items-start justify-between gap-4">
		<div class="flex items-center gap-3">
			{#if game}
				<a href="/games/{game.slug}" class="flex-none" tabindex="-1" aria-hidden="true">
					{#if gameCover}
						<img src={gameCover} alt="" class="h-14 w-10 rounded bg-neutral-800 object-cover" />
					{:else}
						<div class="h-14 w-10 rounded bg-neutral-800"></div>
					{/if}
				</a>
				<div class="flex flex-col gap-0.5">
					<a href="/games/{game.slug}" class="font-medium hover:underline">{game.name}</a>
					<Stars rating={review.rating} class="text-sm" />
				</div>
			{:else}
				<Avatar src={icon} name={review.author.username} />
				<div class="flex flex-col gap-0.5">
					<a href="/users/{review.author.id}" class="font-medium hover:underline">
						{review.author.username}
					</a>
					<Stars rating={review.rating} class="text-sm" />
				</div>
			{/if}
		</div>
		<div class="flex flex-col items-end gap-1">
			<time datetime={review.createdAt} class="text-sm text-neutral-400">
				{dateFormat.format(new Date(review.createdAt))}
			</time>
			{#if currentUserId === review.author.id}
				<form
					method="POST"
					action="?/delete"
					use:enhance={({ cancel }) => {
						if (!confirm('Delete your review?')) return cancel();
						deleting = true;
						return async ({ update }) => {
							await update();
							deleting = false;
						};
					}}
				>
					<input type="hidden" name="reviewId" value={review.id} />
					<button disabled={deleting} class="text-sm text-red-400 hover:underline disabled:opacity-50">
						Delete
					</button>
				</form>
			{/if}
		</div>
	</header>

	<p class="whitespace-pre-line">{review.text}</p>
</article>
