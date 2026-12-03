mergeInto(LibraryManager.library, {
    MuxueLocalMinutes: function () {
        var now = new Date();
        return now.getHours() * 60 + now.getMinutes();
    }
});
