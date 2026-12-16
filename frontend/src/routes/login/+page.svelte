<script lang="ts">
	import { enhance } from '$app/forms';
	import type { PageProps } from './$types';

	let { form }: PageProps = $props();

	let signUp = $state(false);
	let submitting = $state(false);

	const field = 'w-full rounded border border-neutral-700 px-3 py-2';
</script>

<svelte:head>
	<title>{signUp ? 'Sign up' : 'Log in'} · unplayd</title>
</svelte:head>

<main class="mx-auto max-w-sm p-6">
	<h1 class="sr-only">{signUp ? 'Sign up' : 'Log in'}</h1>

	<div role="tablist" class="mb-6 flex border-b border-neutral-800">
		{#each [{ label: 'Log in', value: false }, { label: 'Sign up', value: true }] as tab (tab.label)}
			<button
				type="button"
				role="tab"
				aria-selected={signUp === tab.value}
				onclick={() => (signUp = tab.value)}
				class="-mb-px flex-1 border-b-2 px-4 py-2 text-sm font-medium {signUp === tab.value
					? 'border-white text-white'
					: 'border-transparent text-neutral-400 hover:text-white'}"
			>
				{tab.label}
			</button>
		{/each}
	</div>

	<form
		method="POST"
		action={signUp ? '?/register' : '?/login'}
		class="flex flex-col gap-4"
		use:enhance={() => {
			submitting = true;
			return async ({ update }) => {
				await update({ reset: false });
				submitting = false;
			};
		}}
	>
		<label class="flex flex-col gap-1 text-sm font-medium">
			Username
			<input
				name="username"
				value={form?.username ?? ''}
				required
				maxlength="32"
				autocomplete="username"
				class={field}
			/>
		</label>

		<label class="flex flex-col gap-1 text-sm font-medium">
			Password
			<input
				name="password"
				type="password"
				required
				minlength={signUp ? 8 : undefined}
				autocomplete={signUp ? 'new-password' : 'current-password'}
				class={field}
			/>
			{#if signUp}<span class="text-xs font-normal text-neutral-400">At least 8 characters.</span>{/if}
		</label>

		{#if form?.error}
			<p role="alert" class="text-sm text-red-400">{form.error}</p>
		{/if}

		<button
			disabled={submitting}
			class="rounded bg-white px-4 py-2 font-medium text-black hover:bg-neutral-200 disabled:opacity-50"
		>
			{signUp ? 'Sign up' : 'Log in'}
		</button>
	</form>
</main>
