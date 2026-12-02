mergeInto(LibraryManager.library, {
  MinatoP2P_IsSupported: function () {
    return (typeof window !== "undefined" && window.MinatoP2P && window.MinatoP2P.isSupported()) ? 1 : 0;
  },

  MinatoP2P_CreateRoom: function (codePtr) {
    var code = UTF8ToString(codePtr);
    if (typeof window !== "undefined" && window.MinatoP2P) {
      window.MinatoP2P.createRoom(code);
    }
  },

  MinatoP2P_JoinRoom: function (codePtr) {
    var code = UTF8ToString(codePtr);
    if (typeof window !== "undefined" && window.MinatoP2P) {
      window.MinatoP2P.joinRoom(code);
    }
  },

  MinatoP2P_Send: function (jsonPtr) {
    var json = UTF8ToString(jsonPtr);
    if (typeof window !== "undefined" && window.MinatoP2P) {
      window.MinatoP2P.send(json);
    }
  },

  MinatoP2P_Leave: function () {
    if (typeof window !== "undefined" && window.MinatoP2P) {
      window.MinatoP2P.leave();
    }
  },

  MinatoP2P_PromptRoomCode: function () {
    if (typeof window !== "undefined" && window.MinatoP2P) {
      window.MinatoP2P.promptRoomCode();
    }
  },

  MinatoP2P_CopyInviteUrl: function (codePtr) {
    var code = UTF8ToString(codePtr);
    if (typeof window !== "undefined" && window.MinatoP2P) {
      window.MinatoP2P.copyInviteUrl(code);
    }
  },

  MinatoP2P_GetUrlRoomCode: function () {
    var res = "";
    if (typeof window !== "undefined" && window.MinatoP2P) {
      res = window.MinatoP2P.getUrlRoomCode() || "";
    }
    var len = lengthBytesUTF8(res) + 1;
    var buf = _malloc(len);
    stringToUTF8(res, buf, len);
    return buf;
  }
});
