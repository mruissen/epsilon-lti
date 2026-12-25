<template>
	<div>Loading LTI...</div>
</template>

<script setup lang="ts">
const { prepareLaunch, launch } = useLti()

const { data, error } = await useAsyncData(async () => {
	if (!process.server) {
		return
	}

	const runtimeConfig = useRuntimeConfig()
	const event = useRequestEvent()

	return await prepareLaunch(
		event,
		runtimeConfig.redirectUri,
		runtimeConfig.canvasUrl
	)
})

if (error.value) {
	throw createError({
		statusCode: 400,
		statusMessage: error.value.statusMessage,
		fatal: true,
	})
}

if (process.client && data.value != null) {
	launch(data.value)
}
</script>
