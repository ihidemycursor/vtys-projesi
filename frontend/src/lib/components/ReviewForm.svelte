<script lang="ts">
	import { enhance } from '$app/forms';
	import Star from '#lib/components/Star.svelte';

	let {
		gameId,
		error = null,
		posted = false
	}: { gameId: number; error?: string | null; posted?: boolean } = $props();

	// The rating is 1 to 10 (the API range): each star is worth 2, a half star is worth 1.
	let rating = $state(0);
	let hover = $state(0);
	let text = $state('');
	let submitting = $state(false);

	let shown = $derived(hover || rating);
	let canSubmit = $derived(rating > 0 && text.trim().length > 0 && !submitting);

	// How much of star `star` (1 to 5) is filled, in percent.
	const fill = (star: number) => Math.min(Math.max((shown - 2 * (star - 1)) / 2, 0), 1) * 100;
	const label = (value: number) => `${value / 2} ${value === 2 ? 'star' : 'stars'}`;
</script>

<section aria-labelledby="write-review">
	<h2 id="write-review" class="font-display mb-3 text-lg font-semibold">Write a review</h2>

	{#if posted}
		<p role="status" class="rounded bg-green-950 p-3 text-sm text-green-300">
			Thanks, your review was posted.
		</p>
	{:else}
		<form
			method="POST"
			action="?/review"
			class="flex flex-col gap-3"
			use:enhance={() => {
				submitting = true;
				return async ({ update }) => {
					await update({ reset: false });
					submitting = false;
				};
			}}
		>
			<input type="hidden" name="gameId" value={gameId} />
			<input type="hidden" name="rating" value={rating} />

			<div class="flex items-center justify-between gap-4">
				<div
					role="radiogroup"
					aria-label="Rating"
					class="flex text-3xl leading-none"
				>
					{#each [1, 2, 3, 4, 5] as star (star)}
						<span class="relative inline-block">
							<Star fill={fill(star)} />
							<!-- Two buttons per star: the left half is a half star. -->
							{#each [star * 2 - 1, star * 2] as value, half (value)}
								<button
									type="button"
									role="radio"
									aria-checked={rating === value}
									aria-label={label(value)}
									onmouseenter={() => (hover = value)}
									onmouseleave={() => (hover = 0)}
									onfocus={() => (hover = value)}
									onblur={() => (hover = 0)}
									onclick={() => (rating = value)}
									class="absolute top-0 h-full w-1/2 cursor-pointer {half === 0 ? 'left-0' : 'right-0'}"
								></button>
							{/each}
						</span>
					{/each}
				</div>

				<button
					disabled={!canSubmit}
					class="rounded-xl bg-white px-4 py-2 text-sm font-medium text-black hover:bg-neutral-200 disabled:opacity-50"
				>
					Submit review
				</button>
			</div>

			<textarea
				name="text"
				bind:value={text}
				required
				maxlength="5000"
				rows="5"
				aria-label="Review text"
				placeholder="What did you think of the game?"
				class="w-full rounded-xl bg-white/10 px-3 py-2"
			></textarea>

			{#if error}
				<p role="alert" class="text-sm text-red-400">{error}</p>
			{/if}
		</form>
	{/if}
</section>
