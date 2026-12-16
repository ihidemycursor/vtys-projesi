import { error, fail } from '@sveltejs/kit';
import { PUBLIC_API_BASE_URL } from '$app/env/public';
import { fetchGameBySlug, fetchReviews } from '#lib/api.ts';
import { postReview } from '#lib/server/auth.ts';
import { deleteReviewAction } from '#lib/server/reviews.ts';
import type { Actions, PageServerLoad } from './$types';

const REVIEWS_STEP = 20;
const REVIEWS_MAX = 100; // the API allows at most 100 per request

export const load: PageServerLoad = async ({ fetch, params, url }) => {
	const game = await fetchGameBySlug(PUBLIC_API_BASE_URL, fetch, params.slug);
	if (!game) error(404, 'Game not found');

	// `?reviews=40` shows more reviews; bad values fall back to the first step.
	const asked = Number(url.searchParams.get('reviews'));
	const limit = Number.isInteger(asked) && asked > 0 ? Math.min(asked, REVIEWS_MAX) : REVIEWS_STEP;

	const { total, reviews } = await fetchReviews(PUBLIC_API_BASE_URL, fetch, game.id, limit);
	return {
		game,
		reviews,
		reviewCount: total,
		moreReviews: total > reviews.length && limit < REVIEWS_MAX ? limit + REVIEWS_STEP : null
	};
};

/** The backend answers errors with plain text. */
async function errorMessage(response: Response): Promise<string> {
	if (response.status === 401) return 'Log in to write a review.';
	if (response.status === 409) return 'You already reviewed this game.';
	const text = (await response.text()).trim();
	return text && text.length < 200 ? text : 'Something went wrong. Try again.';
}

export const actions: Actions = {
	review: async ({ request, fetch }) => {
		const form = await request.formData();
		const response = await postReview(fetch, request.headers.get('cookie'), {
			gameId: Number(form.get('gameId')),
			rating: Number(form.get('rating')),
			text: String(form.get('text') ?? '')
		});
		if (!response.ok) return fail(response.status, { error: await errorMessage(response) });
		return { posted: true };
	},

	delete: deleteReviewAction
};
