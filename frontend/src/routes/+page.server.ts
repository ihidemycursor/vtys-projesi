import { PUBLIC_API_BASE_URL } from '$app/env/public';
import { fetchGames } from '#lib/api.ts';
import type { PageServerLoad } from './$types';

// 12 games fill two rows of the widest grid (6 columns); narrower grids show fewer.
export const load: PageServerLoad = async ({ fetch }) => {
	const { games } = await fetchGames(PUBLIC_API_BASE_URL, fetch, { limit: 12 });
	return { games };
};
