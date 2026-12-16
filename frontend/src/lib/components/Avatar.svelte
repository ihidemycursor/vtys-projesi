<script lang="ts">
	/** A round profile picture. Without one, a circle with the first letter of the name. */
	let { src = null, name, class: className = 'size-10' }: { src?: string | null; name: string; class?: string } =
		$props();

	// Array.from keeps a character outside the basic plane (an emoji, for example) in one piece.
	let letter = $derived(Array.from(name.trim())[0]?.toUpperCase() ?? '?');
</script>

{#if src}
	<img {src} alt="Profile picture of {name}" class="flex-none rounded-full bg-neutral-800 object-cover {className}" />
{:else}
	<!-- The letter is sized from the circle (container query units), so it fits any size. -->
	<div
		class="@container flex flex-none items-center justify-center rounded-full bg-white font-semibold text-black select-none {className}"
		role="img"
		aria-label="{name} (no profile picture)"
	>
		<span class="text-[50cqw] leading-none" aria-hidden="true">{letter}</span>
	</div>
{/if}
