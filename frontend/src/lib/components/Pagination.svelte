<script lang="ts">
	let {
		page,
		totalPages,
		href
	}: { page: number; totalPages: number; href: (page: number) => string } = $props();

	// First, last and the pages around the current one; null marks a gap.
	let items = $derived.by(() => {
		const wanted = new Set([1, totalPages, page - 1, page, page + 1]);
		const pages = [...wanted].filter((p) => p >= 1 && p <= totalPages).sort((a, b) => a - b);
		const result: (number | null)[] = [];
		for (const p of pages) {
			const previous = result.at(-1);
			if (previous != null && p - previous > 1) result.push(null);
			result.push(p);
		}
		return result;
	});

	const base = 'rounded border px-3 py-1 text-sm';
	const idle = 'border-neutral-700 hover:bg-neutral-900';
	const disabled = 'border-neutral-800 text-neutral-500';
</script>

{#if totalPages > 1}
	<nav aria-label="Pagination" class="mt-8 flex flex-wrap items-center justify-center gap-2">
		{#if page > 1}
			<a href={href(page - 1)} rel="prev" class="{base} {idle}">Previous</a>
		{:else}
			<span class="{base} {disabled}">Previous</span>
		{/if}

		{#each items as item, i (i)}
			{#if item === null}
				<span class="px-1 text-neutral-500">…</span>
			{:else if item === page}
				<span aria-current="page" class="{base} border-white bg-white text-black">{item}</span>
			{:else}
				<a href={href(item)} class="{base} {idle}">{item}</a>
			{/if}
		{/each}

		{#if page < totalPages}
			<a href={href(page + 1)} rel="next" class="{base} {idle}">Next</a>
		{:else}
			<span class="{base} {disabled}">Next</span>
		{/if}
	</nav>
{/if}
