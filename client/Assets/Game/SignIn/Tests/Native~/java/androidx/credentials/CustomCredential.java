// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials;

import android.os.Bundle;

public class CustomCredential extends Credential {
    public CustomCredential(String type, Bundle data) {
        super(type, data);
    }
}
