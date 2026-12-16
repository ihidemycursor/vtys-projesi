import { error, redirect } from '@sveltejs/kit';
import { PUBLIC_API_BASE_URL } from '$app/env/public';
import { fetchCompany } from '#lib/api.ts';
import type { PageServerLoad } from './$types';

const PAGE_SIZE = 24;

export const load: PageServerLoad = async ({ fetch, params, url }) => {
	// Ids that are not positive whole numbers cannot exist.
	const id = Number(params.id);
	if (!Number.isInteger(id) || id <= 0) error(404, 'Company not found');

	const asked = Number(url.searchParams.get('page'));
	const page = Number.isInteger(asked) && asked >= 1 ? asked : 1;

	const company = await fetchCompany(PUBLIC_API_BASE_URL, fetch, id, {
		limit: PAGE_SIZE,
		offset: (page - 1) * PAGE_SIZE
	});
	if (!company) error(404, 'Company not found');

	const totalPages = Math.max(1, Math.ceil(company.games.total / PAGE_SIZE));
	if (page > totalPages) {
		redirect(307, totalPages === 1 ? `/companies/${id}` : `/companies/${id}?page=${totalPages}`);
	}

	return { company, page, totalPages };
};
