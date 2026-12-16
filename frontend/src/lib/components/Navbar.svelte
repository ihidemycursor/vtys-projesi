<script lang="ts">
	import { page } from '$app/state';

	let { user }: { user: { id: number; username: string } | null } = $props();

	const pages = [
		{ href: '/', label: 'Home' },
		{ href: '/games', label: 'Games' }
	];

	function isActive(href: string) {
		return href === '/' ? page.url.pathname === '/' : page.url.pathname.startsWith(href);
	}
</script>

<!-- Floats at the top: the wrapper is sticky and keeps the page margin around the box. -->
<div class="sticky top-0 z-50 px-6 pt-4">
	<nav class="mx-auto max-w-7xl rounded-2xl bg-white/10 backdrop-blur-md">
		<div class="flex items-center justify-between px-6 py-3">
			<a
				href="/"
				class="font-display inline-block text-xl font-bold tracking-tight transition-transform duration-150 ease-out hover:-rotate-3 motion-reduce:transition-none motion-reduce:hover:transform-none"
				>unplayd</a
			>
			<ul class="flex gap-6 text-sm font-medium">
				{#each pages as { href, label } (href)}
					<li>
						<a
							{href}
							aria-current={isActive(href) ? 'page' : undefined}
							class={isActive(href) ? 'text-white' : 'text-neutral-400 hover:text-white'}
						>
							{label}
						</a>
					</li>
				{/each}
				{#if user}
					{@const onOwnPage = page.url.pathname === `/users/${user.id}`}
					<li>
						<a
							href="/users/{user.id}"
							aria-current={onOwnPage ? 'page' : undefined}
							class={onOwnPage ? 'text-white' : 'text-neutral-400 hover:text-white'}
							>{user.username}</a
						>
					</li>
					<li>
						<form method="POST" action="/login?/logout">
							<button class="text-neutral-400 hover:text-white">Log out</button>
						</form>
					</li>
				{:else}
					<li>
						<a
							href="/login"
							aria-current={isActive('/login') ? 'page' : undefined}
							class={isActive('/login') ? 'text-white' : 'text-neutral-400 hover:text-white'}>Log in</a
						>
					</li>
				{/if}
			</ul>
		</div>
	</nav>
</div>
