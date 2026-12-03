mergeInto(LibraryManager.library, {
    MuxueNativeAudioActive: function() {
        return window.muxueNativeAudioActive === true ? 1 : 0;
    },
    MuxueDispatchLevel: function(id, level) {
        window.dispatchEvent(new CustomEvent('muxue-level', {
            detail: { id: UTF8ToString(id), level: level, gesture: window.muxueListeningGesture === true }
        }));
    }
});
