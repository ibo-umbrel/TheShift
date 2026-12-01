mergeInto(LibraryManager.library, {
    // Publishes the game's status for the automated playtest and the browser console.
    ShiftPostStatus: function (jsonPtr) {
        try {
            window.__shiftStatus = JSON.parse(UTF8ToString(jsonPtr));
        } catch (e) {
            window.__shiftStatusError = String(e);
        }
    },

    ShiftPostEvent: function (textPtr) {
        var text = UTF8ToString(textPtr);
        window.__shiftEvents = window.__shiftEvents || [];
        window.__shiftEvents.push(text);
    }
});
