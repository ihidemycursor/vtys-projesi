<script lang="ts">
	import { goto } from '$app/navigation';
	import type { GameFilters, GameOrder, GameSort } from '#lib/api.ts';

	type Query = {
		q: string;
		sort: GameSort;
		order: GameOrder;
		genre?: number;
		platform?: number;
	};

	let { query, filters }: { query: Query; filters: GameFilters } = $props();

	// Local copies that follow the URL (for example after Reset) and change as the user types.
	let q = $derived(query.q);
	let sort = $derived(query.sort);
	let order = $derived(query.order);
	let genre = $derived(String(query.genre ?? ''));
	let platform = $derived(String(query.platform ?? ''));

	let timer: ReturnType<typeof setTimeout> | undefined;

	/** Goes to page 1 of the list with the current options. Defaults are left out of the URL. */
	function apply() {
		clearTimeout(timer);
		const params = new URLSearchParams();
		if (q.trim()) params.set('q', q.trim());
		if (sort !== 'release') params.set('sort', sort);
		if (order !== 'desc') params.set('order', order);
		if (genre) params.set('genre', genre);
		if (platform) params.set('platform', platform);
		const search = params.toString();
		goto(search ? `/games?${search}` : '/games', { reset: false, replace: true });
	}

	// Typing waits for a short pause, so there is not one request per key.
	function search() {
		clearTimeout(timer);
		timer = setTimeout(apply, 300);
	}

	function toggleOrder() {
		order = order === 'desc' ? 'asc' : 'desc';
		apply();
	}

	const control = 'w-full rounded-xl bg-white/10 px-3 py-2 text-sm';
	const label = 'flex flex-col gap-1 text-sm font-medium';
</script>

<!--
	A GET form, so it still works without JavaScript (the Apply button shows then).
	With JavaScript every change is applied at once.
-->
<form
	method="GET"
	action="/games"
	class="flex flex-col gap-4"
	aria-label="Search, sort and filter"
	onsubmit={(event) => {
		event.preventDefault();
		apply();
	}}
>
	<h2 class="font-display text-sm font-semibold uppercase tracking-wide text-neutral-400">Filters</h2>

	<label class={label}>
		Search
		<input
			type="search"
			name="q"
			bind:value={q}
			oninput={search}
			maxlength="100"
			placeholder="Game name"
			class={control}
		/>
	</label>

	<div class={label}>
		<label for="sort">Sort by</label>
		<div class="flex gap-2">
			<select id="sort" name="sort" bind:value={sort} onchange={apply} class="{control} select-chevron">
				<option value="release">Release date</option>
				<option value="name">Name</option>
				<option value="rating">User rating</option>
			</select>
			<input type="hidden" name="order" value={order} />
			<button
				type="button"
				onclick={toggleOrder}
				aria-label={order === 'desc' ? 'Descending. Switch to ascending' : 'Ascending. Switch to descending'}
				title={order === 'desc' ? 'Descending' : 'Ascending'}
				class="flex-none rounded-xl bg-white/10 px-3 text-sm hover:bg-white/20"
			>
				{order === 'desc' ? '↓' : '↑'}
			</button>
		</div>
	</div>

	{#if filters.genres.length > 0}
		<label class={label}>
			Genre
			<select name="genre" bind:value={genre} onchange={apply} class="{control} select-chevron">
				<option value="">All genres</option>
				{#each filters.genres as option (option.id)}
					<option value={String(option.id)}>{option.name}</option>
				{/each}
			</select>
		</label>
	{/if}

	{#if filters.platforms.length > 0}
		<label class={label}>
			Platform
			<select name="platform" bind:value={platform} onchange={apply} class="{control} select-chevron">
				<option value="">All platforms</option>
				{#each filters.platforms as option (option.id)}
					<option value={String(option.id)}>{option.name}</option>
				{/each}
			</select>
		</label>
	{/if}

	<noscript>
		<button class="rounded-xl bg-white px-4 py-2 text-sm font-medium text-black">Apply</button>
	</noscript>

	<a
		href="/games"
		class="rounded-xl bg-white/10 px-4 py-2 text-center text-sm hover:bg-white/20"
	>
		Reset
	</a>
</form>
