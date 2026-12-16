<script lang="ts">
	import Star from '#lib/components/Star.svelte';

	/** Read-only star rating. `rating` is 1 to 10; each star is worth 2, so half stars show. */
	let { rating, class: className = '' }: { rating: number; class?: string } = $props();

	// How much of star `star` (1 to 5) is filled, in percent.
	const fill = (star: number) => Math.min(Math.max((rating - 2 * (star - 1)) / 2, 0), 1) * 100;
</script>

<span role="img" aria-label="{rating / 2} out of 5 stars" class="inline-flex leading-none {className}">
	{#each [1, 2, 3, 4, 5] as star (star)}
		<Star fill={fill(star)} />
	{/each}
</span>
