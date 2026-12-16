<script lang="ts">
	import { enhance } from '$app/forms';
	import { PUBLIC_API_BASE_URL } from '$app/env/public';
	import { uploadUrl } from '#lib/api.ts';
	import Avatar from '#lib/components/Avatar.svelte';
	import Pagination from '#lib/components/Pagination.svelte';
	import Review from '#lib/components/Review.svelte';
	import type { PageProps } from './$types';

	let { data, form }: PageProps = $props();
	let profile = $derived(data.profile);

	let icon = $derived(profile.icon ? uploadUrl(PUBLIC_API_BASE_URL, profile.icon.url) : null);
	let total = $derived(profile.reviews.total);
	let own = $derived(data.user?.id === profile.id);

	const MAX_BYTES = 2 * 1024 * 1024; // the backend limit
	let picker: HTMLInputElement | undefined = $state();
	let uploader: HTMLFormElement | undefined = $state();
	let uploading = $state(false);
	let tooBig = $state(false);

	// The form is sent as soon as a file is chosen.
	function chosen() {
		const file = picker?.files?.[0];
		tooBig = !!file && file.size > MAX_BYTES;
		if (file && !tooBig) uploader?.requestSubmit();
	}

	let pageHref = $derived((page: number) =>
		page === 1 ? `/users/${profile.id}` : `/users/${profile.id}?page=${page}`
	);
</script>

<svelte:head>
	<title>{profile.username} · unplayd</title>
</svelte:head>

<main class="mx-auto max-w-3xl p-6">
	<header class="mb-8 flex items-center justify-between gap-5">
		<div class="flex items-center gap-5">
			<Avatar src={icon} name={profile.username} class="size-24" />
			<div>
				<h1 class="font-display text-2xl font-bold">{profile.username}</h1>
				<p class="text-neutral-400">{total} {total === 1 ? 'review' : 'reviews'}</p>
			</div>
		</div>

		{#if own}
			<form
				bind:this={uploader}
				method="POST"
				action="?/icon"
				enctype="multipart/form-data"
				use:enhance={() => {
					uploading = true;
					return async ({ update }) => {
						await update({ reset: true });
						uploading = false;
					};
				}}
			>
				<input
					bind:this={picker}
					type="file"
					name="file"
					accept="image/png,image/jpeg,image/webp"
					class="hidden"
					onchange={chosen}
				/>
				<button
					type="button"
					disabled={uploading}
					onclick={() => picker?.click()}
					class="rounded border border-neutral-700 px-4 py-2 text-sm font-medium hover:bg-neutral-900 disabled:opacity-50"
				>
					{uploading ? 'Uploading…' : 'Change profile picture'}
				</button>
			</form>
		{/if}
	</header>

	{#if own && (tooBig || form?.iconError)}
		<p role="alert" class="-mt-4 mb-6 text-right text-sm text-red-400">
			{tooBig ? 'The picture must be at most 2 MB.' : form?.iconError}
		</p>
	{/if}

	{#if profile.reviews.items.length > 0}
		<ul class="flex flex-col gap-3">
			{#each profile.reviews.items as item (item.id)}
				<li>
					<Review
						review={{ ...item, author: { id: profile.id, username: profile.username } }}
						game={item.game}
						currentUserId={data.user?.id}
					/>
				</li>
			{/each}
		</ul>
		<Pagination page={data.page} totalPages={data.totalPages} href={pageHref} />
	{/if}
</main>
