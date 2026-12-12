var WebGLInputMobile = {
    $instances: [],

    WebGLInputMobileRegister: function (touchend) {
        var id = instances.push(null) - 1;

        document.body.addEventListener("touchend", function onTouchEnd() {
            document.body.removeEventListener("touchend", onTouchEnd);
            // Runtime.dynCall is undefined from Unity 2021.2 on (see WebGLInputInit): use makeDynCall there.
            (!!Runtime.dynCall) ? Runtime.dynCall("vi", touchend, [id]) : {{{ makeDynCall("vi", "touchend") }}}(id);
        });

        return id;
    },
    WebGLInputMobileOnFocusOut: function (id, focusout) {
        document.body.addEventListener("focusout", function onFocusOut() {
            document.body.removeEventListener("focusout", onFocusOut);
            (!!Runtime.dynCall) ? Runtime.dynCall("vi", focusout, [id]) : {{{ makeDynCall("vi", "focusout") }}}(id);
        });
    },
}

autoAddDeps(WebGLInputMobile, '$instances');
mergeInto(LibraryManager.library, WebGLInputMobile);
