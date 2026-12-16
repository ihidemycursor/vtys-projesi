export type Cover = {
	imageId: string;
	url: string;
};

export type GameSummary = {
	id: number;
	name: string;
	slug: string;
	firstReleaseDate: string | null;
	cover: Cover | null;
};

export type GameList = {
	total: number;
	limit: number;
	offset: number;
	games: GameSummary[];
};

export type NamedRef = { id: number; name: string | null };

export type Company = { id: number; name: string; slug: string | null };

export type InvolvedCompany = {
	id: number;
	developer: boolean | null;
	porting: boolean | null;
	publisher: boolean | null;
	supporting: boolean | null;
	company: Company | null;
};

export type Platform = { id: number; name: string; abbreviation: string | null };

export type ReleaseDate = {
	id: number;
	date: string;
	platform: NamedRef | null;
	region: NamedRef | null;
	status: NamedRef | null;
};

export type Review = {
	id: number;
	/** 1 to 10; each star is worth 2 */
	rating: number;
	text: string;
	createdAt: string;
	updatedAt: string | null;
	author: { id: number; username: string; icon?: { url: string } | null };
};

export type Image = {
	id: number;
	imageId: string | null;
	width: number | null;
	height: number | null;
	imageType: NamedRef | null;
};

export type GameDetails = {
	id: number;
	name: string;
	slug: string | null;
	summary: string | null;
	storyline: string | null;
	firstReleaseDate: string | null;
	status: NamedRef | null;
	type: NamedRef | null;
	genres: { id: number; name: string }[];
	platforms: Platform[];
	alternativeNames: { id: number; name: string; comment: string | null }[];
	cover: Cover | null;
	artworks: Image[];
	screenshots: Image[];
	involvedCompanies: InvolvedCompany[];
	releaseDates: ReleaseDate[];
};

/** Build a full IGDB image URL from an image id (the API gives no scheme and a thumbnail size). */
export function imageUrl(imageId: string, size: string): string {
	return `https://images.igdb.com/igdb/image/upload/${size}/${imageId}.jpg`;
}

export function coverUrl(cover: Cover | null, size = 't_cover_big'): string | null {
	return cover ? imageUrl(cover.imageId, size) : null;
}

export type GameSort = 'release' | 'name' | 'rating';
export type GameOrder = 'asc' | 'desc';

export type GameListParams = {
	limit?: number;
	offset?: number;
	sort?: GameSort;
	order?: GameOrder;
	q?: string;
	genre?: number;
	platform?: number;
};

export type FilterOption = { id: number; name: string };
export type GameFilters = { genres: FilterOption[]; platforms: FilterOption[] };

/** Genres and platforms that can be used as filters. Empty lists when the backend cannot say. */
export async function fetchFilters(baseUrl: string, fetchFn: typeof fetch): Promise<GameFilters> {
	try {
		const response = await fetchFn(`${baseUrl}/api/games/filters`);
		if (response.ok) return response.json();
	} catch {
		// fall through: the page works without filter options
	}
	return { genres: [], platforms: [] };
}

export async function fetchGames(
	baseUrl: string,
	fetchFn: typeof fetch,
	params: GameListParams = {}
): Promise<GameList> {
	const query = new URLSearchParams();
	for (const [key, value] of Object.entries(params)) {
		if (value !== undefined && value !== '' && value !== 0) query.set(key, String(value));
	}

	const response = await fetchFn(`${baseUrl}/api/games?${query}`);
	if (!response.ok) throw new Error(`Games request failed: ${response.status}`);
	return response.json();
}

/** The game with this slug, or null when the backend does not know it (404). */
export async function fetchGameBySlug(
	baseUrl: string,
	fetchFn: typeof fetch,
	slug: string
): Promise<GameDetails | null> {
	const response = await fetchFn(`${baseUrl}/api/games/by-slug/${encodeURIComponent(slug)}`);
	if (response.status === 404) return null;
	if (!response.ok) throw new Error(`Game request failed: ${response.status}`);
	return response.json();
}

export type ReviewList = { total: number; reviews: Review[] };

/** The newest reviews of a game (the API sorts newest first) and the total number. */
export async function fetchReviews(
	baseUrl: string,
	fetchFn: typeof fetch,
	gameId: number,
	limit: number
): Promise<ReviewList> {
	const response = await fetchFn(`${baseUrl}/api/games/${gameId}/reviews?limit=${limit}`);
	if (!response.ok) throw new Error(`Reviews request failed: ${response.status}`);
	return response.json();
}

export type CompanyRoles = {
	developer: boolean;
	porting: boolean;
	publisher: boolean;
	supporting: boolean;
};

export type CompanyDetails = {
	id: number;
	name: string;
	slug: string | null;
	/** ISO 3166-1 numeric code */
	country: number | null;
	description: string | null;
	startDate: string | null;
	url: string | null;
	games: {
		total: number;
		limit: number;
		offset: number;
		items: (GameSummary & { roles: CompanyRoles })[];
	};
};

/** A company and a page of its games, or null when the backend does not know it (404). */
export async function fetchCompany(
	baseUrl: string,
	fetchFn: typeof fetch,
	id: number,
	params: { limit: number; offset: number }
): Promise<CompanyDetails | null> {
	const query = new URLSearchParams({ limit: String(params.limit), offset: String(params.offset) });
	const response = await fetchFn(`${baseUrl}/api/companies/${id}?${query}`);
	if (response.status === 404) return null;
	if (!response.ok) throw new Error(`Company request failed: ${response.status}`);
	return response.json();
}

export type UserIcon = { id: number; url: string };

export type UserReview = {
	id: number;
	rating: number;
	text: string;
	createdAt: string;
	updatedAt: string | null;
	game: { id: number; name: string; slug: string | null; cover: Cover | null };
};

export type UserProfile = {
	id: number;
	username: string;
	createdAt: string;
	icon: UserIcon | null;
	reviews: { total: number; limit: number; offset: number; items: UserReview[] };
};

/** A user and a page of their reviews, or null when the backend does not know the user (404). */
export async function fetchUser(
	baseUrl: string,
	fetchFn: typeof fetch,
	id: number,
	params: { limit: number; offset: number }
): Promise<UserProfile | null> {
	const query = new URLSearchParams({ limit: String(params.limit), offset: String(params.offset) });
	const response = await fetchFn(`${baseUrl}/api/users/${id}?${query}`);
	if (response.status === 404) return null;
	if (!response.ok) throw new Error(`User request failed: ${response.status}`);
	return response.json();
}

/** The backend serves uploaded pictures itself; the profile only has the path (`/uploads/...`). */
export function uploadUrl(baseUrl: string, path: string): string {
	return path.startsWith('/') ? `${baseUrl}${path}` : path;
}
