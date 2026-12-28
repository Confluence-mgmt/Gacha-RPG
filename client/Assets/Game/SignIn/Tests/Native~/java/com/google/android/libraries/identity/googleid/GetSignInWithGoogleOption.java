// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package com.google.android.libraries.identity.googleid;

import androidx.credentials.CredentialOption;

public final class GetSignInWithGoogleOption extends CredentialOption {
    public final String serverClientId;
    public final String nonce;

    private GetSignInWithGoogleOption(String serverClientId, String nonce) {
        this.serverClientId = serverClientId;
        this.nonce = nonce;
    }

    public static final class Builder {
        private final String serverClientId;
        private String nonce;

        public Builder(String serverClientId) {
            this.serverClientId = serverClientId;
        }

        public Builder setNonce(String nonce) {
            this.nonce = nonce;
            return this;
        }

        public GetSignInWithGoogleOption build() {
            return new GetSignInWithGoogleOption(serverClientId, nonce);
        }
    }
}
