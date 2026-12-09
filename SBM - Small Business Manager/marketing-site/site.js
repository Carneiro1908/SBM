(() => {
  const target = window.SBM_CONFIG?.programUrl
  document.querySelectorAll('.login-link').forEach((link) => {
    if (target) {
      link.href = target
      link.target = '_blank'
      link.rel = 'noopener noreferrer'
    } else {
      link.hidden = true
    }
  })

  document.querySelector('#year').textContent = String(new Date().getFullYear())

  const video = document.querySelector('.video-frame video')
  video.defaultPlaybackRate = 1.15
  video.playbackRate = 1.15
  video.preservesPitch = true
})()
