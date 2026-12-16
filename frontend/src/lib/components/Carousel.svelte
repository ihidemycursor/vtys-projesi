<script lang="ts">
	export type Slide = { src: string; alt: string };

	let { slides, label }: { slides: Slide[]; label: string } = $props();

	let track: HTMLElement | undefined = $state();
	let index = $state(0);

	// The current slide is the one whose centre is closest to the centre of the track.
	function onscroll() {
		if (!track) return;
		const middle = track.scrollLeft + track.clientWidth / 2;
		let best = 0;
		let bestDistance = Infinity;
		for (const [i, el] of Array.from(track.children).entries()) {
			const slide = el as HTMLElement;
			const distance = Math.abs(slide.offsetLeft + slide.offsetWidth / 2 - middle);
			if (distance < bestDistance) {
				best = i;
				bestDistance = distance;
			}
		}
		index = best;
	}

	function go(target: number) {
		const next = Math.min(Math.max(target, 0), slides.length - 1);
		(track?.children[next] as HTMLElement | undefined)?.scrollIntoView({
			behavior: 'smooth',
			inline: 'center',
			block: 'nearest'
		});
	}

	const button =
		'absolute top-1/2 z-20 flex size-7 -translate-y-1/2 items-center justify-center rounded-full bg-black/60 pb-0.5 text-lg leading-none text-white hover:bg-black/80 disabled:hidden';
</script>

<div role="group" aria-roledescription="carousel" aria-label={label} class="relative overflow-hidden rounded-xl bg-neutral-900">
	<!--
		The track has 6% side padding and each slide fills the rest (88%). Slides overlap their
		neighbours through negative side margins; the neighbours are scaled down and sit under the
		current slide, so about 6% of each shows at the edges.
	-->
	<div
		bind:this={track}
		{onscroll}
		class="flex snap-x snap-mandatory items-center overflow-x-auto px-[6%] py-2 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
	>
		{#each slides as slide, i (i)}
			<!-- svelte-ignore a11y_click_events_have_key_events, a11y_no_noninteractive_element_interactions -->
			<img
				src={slide.src}
				alt={slide.alt}
				loading="lazy"
				aria-roledescription="slide"
				aria-current={i === index ? 'true' : undefined}
				onclick={() => go(i)}
				class="relative -mx-[5%] aspect-video w-full flex-none snap-center rounded-lg bg-neutral-800 object-cover transition duration-300 {i ===
				index
					? 'z-10 scale-100 shadow-lg'
					: 'scale-85 cursor-pointer opacity-60'}"
			/>
		{/each}
	</div>

	{#if slides.length > 1}
		<button
			type="button"
			aria-label="Previous slide"
			disabled={index === 0}
			onclick={() => go(index - 1)}
			class="{button} left-0">‹</button
		>
		<button
			type="button"
			aria-label="Next slide"
			disabled={index === slides.length - 1}
			onclick={() => go(index + 1)}
			class="{button} right-0">›</button
		>
		<span class="absolute bottom-4 left-1/2 z-20 -translate-x-1/2 rounded bg-black/60 px-2 py-0.5 text-xs text-white">
			{index + 1} / {slides.length}
		</span>
	{/if}
</div>
