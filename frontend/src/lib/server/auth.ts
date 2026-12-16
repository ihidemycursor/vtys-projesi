import type { Cookies } from '@sveltejs/kit';
import { PUBLIC_API_BASE_URL } from '$app/env/public';

export const SESSION_COOKIE = 'unplayd_session';
const SESSION_MAX_AGE = 6 * 60 * 60; // the backend cookie is valid for 6 hours

export type User = { id: number; username: string };

/** The signed-in user for the session cookie in this request, or null. */
export async function fetchCurrentUser(fetchFn: typeof fetch, cookieHeader: string | null) {
	if (!cookieHeader?.includes(`${SESSION_COOKIE}=`)) return null;
	const response = await fetchFn(`${PUBLIC_API_BASE_URL}/api/users/me`, {
		headers: { cookie: cookieHeader }
	});
	return response.ok ? ((await response.json()) as User) : null;
}

/** Calls a backend user endpoint (register, login) with a username and password. */
export async function postCredentials(
	fetchFn: typeof fetch,
	endpoint: 'login' | 'register',
	username: string,
	password: string
) {
	return fetchFn(`${PUBLIC_API_BASE_URL}/api/users/${endpoint}`, {
		method: 'POST',
		headers: { 'content-type': 'application/json' },
		body: JSON.stringify({ username, password })
	});
}

/**
 * Passes the session cookie of a backend response on to the browser. The backend
 * is called from the server, so its Set-Cookie does not reach the browser by itself.
 */
export function forwardSession(response: Response, cookies: Cookies, secure: boolean) {
	for (const header of response.headers.getSetCookie()) {
		const [pair] = header.split(';');
		const separator = pair.indexOf('=');
		if (pair.slice(0, separator).trim() !== SESSION_COOKIE) continue;
		// The value is already encoded by the backend; do not encode it again.
		cookies.set(SESSION_COOKIE, pair.slice(separator + 1), {
			path: '/',
			httpOnly: true,
			sameSite: 'lax',
			secure,
			maxAge: SESSION_MAX_AGE,
			encode: (value) => value
		});
	}
}

export async function endSession(fetchFn: typeof fetch, cookies: Cookies, cookieHeader: string | null) {
	await fetchFn(`${PUBLIC_API_BASE_URL}/api/users/logout`, {
		method: 'POST',
		headers: cookieHeader ? { cookie: cookieHeader } : {}
	});
	cookies.delete(SESSION_COOKIE, { path: '/' });
}

/** Posts a review as the signed-in user; the author comes from the session cookie. */
export async function postReview(
	fetchFn: typeof fetch,
	cookieHeader: string | null,
	review: { gameId: number; rating: number; text: string }
) {
	return fetchFn(`${PUBLIC_API_BASE_URL}/api/reviews`, {
		method: 'POST',
		headers: { 'content-type': 'application/json', ...(cookieHeader ? { cookie: cookieHeader } : {}) },
		body: JSON.stringify(review)
	});
}

/** Deletes a review. The backend only allows the author and answers 404 for anyone else. */
export async function deleteReview(fetchFn: typeof fetch, cookieHeader: string | null, reviewId: number) {
	return fetchFn(`${PUBLIC_API_BASE_URL}/api/reviews/${reviewId}`, {
		method: 'DELETE',
		headers: cookieHeader ? { cookie: cookieHeader } : {}
	});
}

/** Sends a profile picture for the signed-in user. The backend checks size and type. */
export async function putIcon(fetchFn: typeof fetch, cookieHeader: string | null, file: File) {
	const body = new FormData();
	body.append('file', file);
	// No content-type header: fetch adds the multipart one with its boundary.
	return fetchFn(`${PUBLIC_API_BASE_URL}/api/users/me/icon`, {
		method: 'PUT',
		headers: cookieHeader ? { cookie: cookieHeader } : {},
		body
	});
}
