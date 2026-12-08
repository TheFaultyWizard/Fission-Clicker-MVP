function playSound(name, volume = 1) {
    const audio = new Audio(`/audio/${name}`);
    audio.volume = volume;

    audio.play().catch(error => {
        console.error("Audio playback failed:", error);
    });
}