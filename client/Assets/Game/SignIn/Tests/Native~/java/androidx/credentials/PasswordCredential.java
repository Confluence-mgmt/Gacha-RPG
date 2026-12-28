// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials;

import android.os.Bundle;

public final class PasswordCredential extends Credential {
    public PasswordCredential() {
        super("android.credentials.TYPE_PASSWORD_CREDENTIAL", new Bundle("a.b.c"));
    }
}
