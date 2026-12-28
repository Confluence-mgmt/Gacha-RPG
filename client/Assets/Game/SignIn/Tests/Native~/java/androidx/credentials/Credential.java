// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials;

import android.os.Bundle;

public abstract class Credential {
    private final String type;
    private final Bundle data;

    Credential(String type, Bundle data) {
        this.type = type;
        this.data = data;
    }

    public final String getType() {
        return type;
    }

    public final Bundle getData() {
        return data;
    }
}
