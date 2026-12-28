// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials;

public final class GetCredentialRequest {
    public final CredentialOption option;

    private GetCredentialRequest(CredentialOption option) {
        this.option = option;
    }

    public static final class Builder {
        private CredentialOption option;

        public Builder addCredentialOption(CredentialOption option) {
            this.option = option;
            return this;
        }

        public GetCredentialRequest build() {
            return new GetCredentialRequest(option);
        }
    }
}
