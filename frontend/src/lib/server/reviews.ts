import { fail } from '@sveltejs/kit';
import { deleteReview } from '#lib/server/auth.ts';

/** The `delete` form action for pages that list reviews. The backend lets only the author delete. */
export async function deleteReviewAction({ request, fetch }: { request: Request; fetch: typeof globalThis.fetch }) {
	const form = await request.formData();
	const response = await deleteReview(fetch, request.headers.get('cookie'), Number(form.get('reviewId')));
	if (response.status === 401) return fail(401, { deleteError: 'Log in to delete a review.' });
	if (!response.ok) return fail(response.status, { deleteError: 'The review could not be deleted.' });
	return { deleted: true };
}
