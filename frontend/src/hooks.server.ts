import { fetchCurrentUser } from '#lib/server/auth.ts';
import type { Handle } from '@sveltejs/kit/hooks';

export const handle: Handle = async ({ event, resolve }) => {
	event.locals.user = await fetchCurrentUser(event.fetch, event.request.headers.get('cookie'));
	return resolve(event);
};
