<script lang="ts">
	/** A game cover that turns towards the mouse cursor on hover. `src` null shows a "No cover" box. */
	let { src, name, lazy = false }: { src: string | null; name: string; lazy?: boolean } = $props();

	const MAX_TILT = 10; // degrees
	const SCALE = 1.06;

	let transform = $state('');

	// The side the cursor is on tilts towards the viewer.
	function tilt(event: PointerEvent) {
		if (event.pointerType !== 'mouse') return;
		if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
		const box = (event.currentTarget as HTMLElement).getBoundingClientRect();
		const x = (event.clientX - box.left) / box.width - 0.5; // -0.5 (left) to 0.5 (right)
		const y = (event.clientY - box.top) / box.height - 0.5; // -0.5 (top) to 0.5 (bottom)
		transform = `scale(${SCALE}) rotateX(${-y * 2 * MAX_TILT}deg) rotateY(${x * 2 * MAX_TILT}deg)`;
	}
</script>

<!-- svelte-ignore a11y_no_static_element_interactions (a visual effect only) -->
<!-- The wrapper stays still, so the hover area does not move with the cover. -->
<div
	class="group/cover relative perspective-distant hover:z-10"
	onpointermove={tilt}
	onpointerleave={() => (transform = '')}
>
	<div
		class="aspect-[3/4] overflow-hidden rounded-lg bg-neutral-800 shadow-none transition-[transform,box-shadow] duration-150 ease-out group-hover/cover:shadow-lg motion-reduce:transition-none"
		style:transform={transform || undefined}
	>
		{#if src}
			<img {src} alt="Cover of {name}" loading={lazy ? 'lazy' : undefined} class="h-full w-full object-cover" />
		{:else}
			<div class="flex h-full items-center justify-center text-sm text-neutral-400">No cover</div>
		{/if}
	</div>
</div>
