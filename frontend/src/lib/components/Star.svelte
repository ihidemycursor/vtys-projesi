<script lang="ts">
	/** One star: a black outline, filled in black from the left up to `fill` percent. Sized by font size (1em). */
	let { fill }: { fill: number } = $props();

	const PATH = 'M12 2.5l2.9 6.1 6.6.8-4.9 4.6 1.3 6.6L12 17.3 6.1 20.6l1.3-6.6L2.5 9.4l6.6-.8z';
</script>

<span class="relative inline-block size-[1em] text-white" aria-hidden="true">
	<svg
		viewBox="0 0 24 24"
		fill="none"
		stroke="currentColor"
		stroke-width="1.5"
		stroke-linejoin="round"
		class="absolute inset-0 size-full"
	>
		<path d={PATH} />
	</svg>
	<span class="absolute inset-y-0 left-0 overflow-hidden" style="width: {fill}%">
		<svg
			viewBox="0 0 24 24"
			fill="currentColor"
			stroke="currentColor"
			stroke-width="1.5"
			stroke-linejoin="round"
			class="size-[1em] max-w-none flex-none"
		>
			<path d={PATH} />
		</svg>
	</span>
</span>
