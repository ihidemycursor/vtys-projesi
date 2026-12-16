import { defineEnvVars } from '@sveltejs/kit/env';

export const variables = defineEnvVars({
	PUBLIC_API_BASE_URL: {
		public: true,
		schema: (value) => value || 'http://localhost:5083',
		description: 'Base URL of the unplayd backend API'
	}
});
