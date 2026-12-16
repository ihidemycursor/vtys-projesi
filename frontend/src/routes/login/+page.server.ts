import { fail, redirect } from '@sveltejs/kit';
import { endSession, forwardSession, postCredentials } from '#lib/server/auth.ts';
import type { Actions, PageServerLoad } from './$types';

export const load: PageServerLoad = ({ locals }) => {
	if (locals.user) redirect(303, '/');
};

/** The backend answers errors with plain text; a 429 has no body. */
async function errorMessage(response: Response): Promise<string> {
	if (response.status === 429) return 'Too many attempts. Try again in a minute.';
	const text = (await response.text()).trim();
	return text && text.length < 200 ? text : 'Something went wrong. Try again.';
}

async function readCredentials(request: Request) {
	const form = await request.formData();
	return {
		username: String(form.get('username') ?? ''),
		password: String(form.get('password') ?? '')
	};
}

export const actions: Actions = {
	login: async ({ request, fetch, cookies, url }) => {
		const { username, password } = await readCredentials(request);
		const response = await postCredentials(fetch, 'login', username, password);
		if (!response.ok) return fail(response.status, { username, error: await errorMessage(response) });

		forwardSession(response, cookies, url.protocol === 'https:');
		redirect(303, '/');
	},

	// Registering does not start a session, so log in right after it.
	register: async ({ request, fetch, cookies, url }) => {
		const { username, password } = await readCredentials(request);

		const created = await postCredentials(fetch, 'register', username, password);
		if (!created.ok) return fail(created.status, { username, error: await errorMessage(created) });

		const response = await postCredentials(fetch, 'login', username, password);
		if (!response.ok) return fail(response.status, { username, error: await errorMessage(response) });

		forwardSession(response, cookies, url.protocol === 'https:');
		redirect(303, '/');
	},

	logout: async ({ request, fetch, cookies }) => {
		await endSession(fetch, cookies, request.headers.get('cookie'));
		redirect(303, '/');
	}
};
