import { redirect } from '@sveltejs/kit';
import { PUBLIC_API_BASE_URL } from '$app/env/public';
import { fetchFilters, fetchGames, type GameOrder, type GameSort } from '#lib/api.ts';
import type { PageServerLoad } from './$types';

const PAGE_SIZE = 48;
const MAX_SEARCH_LENGTH = 100; // the API limit

const SORTS: GameSort[] = ['release', 'name', 'rating'];
const ORDERS: GameOrder[] = ['asc', 'desc'];

const positiveInt = (value: string | null) => {
	const n = Number(value);
	return Number.isInteger(n) && n > 0 ? n : undefined;
};

// Loaded on the server: the backend has no CORS policy, so the browser cannot call it directly.
// Values that are not valid are ignored, so a bad link shows the default list, not an error.
export const load: PageServerLoad = async ({ fetch, url }) => {
	const params = url.searchParams;
	const sort = SORTS.find((s) => s === params.get('sort'));
	const query = {
		q: (params.get('q') ?? '').trim().slice(0, MAX_SEARCH_LENGTH),
		sort: sort ?? 'release',
		// Descending is the default for every sort (the API default for names is ascending).
		order: ORDERS.find((o) => o === params.get('order')) ?? 'desc',
		genre: positiveInt(params.get('genre')),
		platform: positiveInt(params.get('platform'))
	};
	const page = positiveInt(params.get('page')) ?? 1;

	const [list, filters] = await Promise.all([
		fetchGames(PUBLIC_API_BASE_URL, fetch, {
			...query,
			limit: PAGE_SIZE,
			offset: (page - 1) * PAGE_SIZE
		}),
		fetchFilters(PUBLIC_API_BASE_URL, fetch)
	]);

	const totalPages = Math.max(1, Math.ceil(list.total / PAGE_SIZE));
	if (page > totalPages) {
		const target = new URL(url);
		if (totalPages === 1) target.searchParams.delete('page');
		else target.searchParams.set('page', String(totalPages));
		redirect(307, target.pathname + target.search);
	}

	return { list, filters, query, page, totalPages };
};
