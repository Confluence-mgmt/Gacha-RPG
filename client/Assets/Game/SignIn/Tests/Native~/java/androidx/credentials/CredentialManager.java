// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials;

import android.content.Context;
import android.os.CancellationSignal;
import androidx.credentials.exceptions.GetCredentialException;
import java.util.concurrent.Executor;

public interface CredentialManager {
    /** What Ends.java put here. */
    CredentialManager[] NOW = new CredentialManager[1];

    static CredentialManager create(Context context) {
        return NOW[0];
    }

    void getCredentialAsync(Context context, GetCredentialRequest request, CancellationSignal cancellationSignal, Executor executor,
            CredentialManagerCallback<GetCredentialResponse, GetCredentialException> callback);
}
