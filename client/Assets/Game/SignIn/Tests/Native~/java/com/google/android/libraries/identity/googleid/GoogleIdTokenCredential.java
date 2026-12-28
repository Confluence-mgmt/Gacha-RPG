// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package com.google.android.libraries.identity.googleid;

import android.os.Bundle;
import androidx.credentials.CustomCredential;

public final class GoogleIdTokenCredential extends CustomCredential {
    public static final String TYPE_GOOGLE_ID_TOKEN_CREDENTIAL = "com.google.android.libraries.identity.googleid.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL";
    public static final String TYPE_GOOGLE_ID_TOKEN_SIWG_CREDENTIAL = "com.google.android.libraries.identity.googleid.TYPE_GOOGLE_ID_TOKEN_SIWG_CREDENTIAL";

    private GoogleIdTokenCredential(Bundle data) {
        super(TYPE_GOOGLE_ID_TOKEN_CREDENTIAL, data);
    }

    public static GoogleIdTokenCredential createFrom(Bundle data) {
        if (data.token == null) throw new IllegalArgumentException("someone@example.com has no token");
        return new GoogleIdTokenCredential(data);
    }

    public String getIdToken() {
        return getData().token;
    }
}
