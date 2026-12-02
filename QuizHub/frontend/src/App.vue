<script setup>
import { computed, onBeforeUnmount, ref } from 'vue'
import AdminView from './views/AdminView.vue'
import PlayerView from './views/PlayerView.vue'

const mode = ref(new URLSearchParams(window.location.search).get('mode') || '')
const isAdmin = computed(() => mode.value === 'admin')
const quizStarted = ref(false)

window.history.replaceState({
  ...(window.history.state || {}),
  quizHubMode: mode.value
}, '')

function selectMode(nextMode) {
  window.history.pushState({
    ...(window.history.state || {}),
    quizHubMode: nextMode
  }, '')
  mode.value = nextMode
}

function handlePopState(event) {
  if (quizStarted.value) {
    window.history.pushState({
      ...(window.history.state || {}),
      quizHubMode: mode.value
    }, '')
    return
  }

  const previousMode = event.state?.quizHubMode
  mode.value = previousMode === 'admin' || previousMode === 'player' ? previousMode : ''
}

window.addEventListener('popstate', handlePopState)
onBeforeUnmount(() => window.removeEventListener('popstate', handlePopState))
</script>

<template>
  <main>
    <div v-if="!mode" class="mode-picker">
      <div class="brand-mark"><span>QH</span> QUIZHUB</div>
      <p class="eyebrow" style="margin-top: 24px;">LIVE MULTIPLAYER QUIZ</p>
      <h1>Wissen testen.<br /><em>Gemeinsam</em> spielen.</h1>
      <p class="intro">Das vielseitige Live-Quiz für Events, Partys, Unterricht und Wissensthemen aller Art — wie Kahoot, modular und direkt im Browser.</p>
      <div class="mode-actions">
        <button class="primary-action" @click="selectMode('admin')">Quiz Hosten <span>→</span></button>
        <button class="secondary-action" @click="selectMode('player')">Quiz Beitreten</button>
      </div>
    </div>
    <AdminView v-else-if="isAdmin" @quiz-started="quizStarted = true" />
    <PlayerView v-else @quiz-started="quizStarted = true" />
  </main>
</template>
