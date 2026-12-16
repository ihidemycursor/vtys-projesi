import { error, fail, redirect } from '@sveltejs/kit';
import { PUBLIC_API_BASE_URL } from '$app/env/public';
import { fetchUser } from '#lib/api.ts';
import { putIcon } from '#lib/server/auth.ts';
import { deleteReviewAction } from '#lib/server/reviews.ts';
import type { Actions, PageServerLoad } from './$types';

const PAGE_SIZE = 20;

export const load: PageServerLoad = async ({ fetch, params, url }) => {
	// Ids that are not positive whole numbers cannot exist.
	const id = Number(params.id);
	if (!Number.isInteger(id) || id <= 0) error(404, 'User not found');

	const asked = Number(url.searchParams.get('page'));
	const page = Number.isInteger(asked) && asked >= 1 ? asked : 1;

	const profile = await fetchUser(PUBLIC_API_BASE_URL, fetch, id, {
		limit: PAGE_SIZE,
		offset: (page - 1) * PAGE_SIZE
	});
	if (!profile) error(404, 'User not found');

	const totalPages = Math.max(1, Math.ceil(profile.reviews.total / PAGE_SIZE));
	if (page > totalPages) redirect(307, totalPages === 1 ? `/users/${id}` : `/users/${id}?page=${totalPages}`);

	return { profile, page, totalPages };
};

/** The backend answers errors with plain text. */
async function iconError(response: Response): Promise<string> {
	if (response.status === 401) return 'Log in to change your picture.';
	if (response.status === 413) return 'The picture must be at most 2 MB.';
	if (response.status === 415) return 'The picture must be a PNG, JPEG or WebP file.';
	if (response.status === 429) return 'Too many uploads. Try again in a minute.';
	const text = (await response.text()).trim();
	return text && text.length < 200 ? text : 'The picture could not be changed.';
}

export const actions: Actions = {
	delete: deleteReviewAction,

	// Changes the picture of the signed-in user. The backend takes the user from the session,
	// so the id in the URL does not matter here.
	icon: async ({ request, fetch }) => {
		const file = (await request.formData()).get('file');
		if (!(file instanceof File) || file.size === 0) return fail(400, { iconError: 'Choose a picture first.' });

		const response = await putIcon(fetch, request.headers.get('cookie'), file);
		if (!response.ok) return fail(response.status, { iconError: await iconError(response) });
		return { iconChanged: true };
	}
};
