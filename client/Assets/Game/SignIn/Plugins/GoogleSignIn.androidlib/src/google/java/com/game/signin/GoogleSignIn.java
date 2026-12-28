package com.game.signin;

import android.app.Activity;
import android.os.CancellationSignal;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.GetCredentialProviderConfigurationException;
import androidx.credentials.exceptions.GetCredentialUnsupportedException;
import androidx.credentials.exceptions.NoCredentialException;
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import java.util.Locale;

/**
 * Google's own window for signing in. Called from SignIn/Phone/AndroidGoogle.cs. Our own code after
 * developer.android.com/identity/sign-in/credential-manager-siwg-implementation: the flow of the button, which also offers to add an account.
 *
 * Only the token leaves this class. Google hands over name, email and picture beside it, unasked: they are never read.
 * Nothing is thrown at the caller, and nothing is logged. The words are in SignIn/Logic/PhoneAnswers.cs.
 */
public final class GoogleSignIn {
    // Asked by the thread of the game, changed by that of the window: only under the lock of this class.
    private static String state = "";
    private static CancellationSignal live;

    private GoogleSignIn() {}

    /** The switch in build.gradle is on. */
    public static boolean isHere() {
        return true;
    }

    public static void open(Activity from, String serverClientId, String nonce) {
        CancellationSignal mine = new CancellationSignal();
        synchronized (GoogleSignIn.class) {
            close();
            live = mine;
            state = "open";
        }
        from.runOnUiThread(() -> {
            try {
                GetCredentialRequest request = new GetCredentialRequest.Builder()
                        .addCredentialOption(new GetSignInWithGoogleOption.Builder(serverClientId).setNonce(nonce).build())
                        .build();
                CredentialManager.create(from).getCredentialAsync(from, request, mine, Runnable::run, new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                    @Override
                    public void onResult(GetCredentialResponse response) {
                        String said;
                        try {
                            said = read(response.getCredential());
                        } catch (Exception e) { // GoogleIdTokenParsingException is none of the RuntimeExceptions, and Kotlin does not announce it
                            said = failed(e);
                        }
                        end(mine, said);
                    }

                    @Override
                    public void onError(GetCredentialException problem) {
                        end(mine, read(problem));
                    }
                });
            } catch (RuntimeException | LinkageError e) {
                end(mine, failed(e)); // LinkageError: a library is missing in this build
            }
        });
    }

    /** "open" until it is over, then what came of it. */
    public static synchronized String state() {
        return state;
    }

    /** Away with the window and with the token. What still comes from it is of no matter. */
    public static synchronized void close() {
        CancellationSignal gone = live;
        live = null;
        state = "";
        if (gone != null) gone.cancel();
    }

    private static synchronized void end(CancellationSignal whose, String said) {
        if (live != whose) return; // closed, or another one is open by now
        state = said;
    }

    private static String read(Credential credential) {
        if (!(credential instanceof CustomCredential)) return "failed:not from Google";
        String type = credential.getType();
        if (!type.equals(GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL) && !type.equals(GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_SIWG_CREDENTIAL)) return "failed:not from Google";
        return "token:" + GoogleIdTokenCredential.createFrom(credential.getData()).getIdToken();
    }

    private static String read(GetCredentialException problem) {
        if (problem instanceof GetCredentialCancellationException) {
            // Seen by many, not on Google's pages: "[16] Account reauth failed." comes as a cancellation too, after the player chose an account.
            // Mostly the app is not registered at Google with its key. Saying nothing would leave the player standing there.
            String text = problem.getMessage();
            return text != null && text.toLowerCase(Locale.ROOT).contains("reauth") ? "failed:reauth" : "cancelled";
        }
        if (problem instanceof NoCredentialException) return "no-account";
        // Google Play is missing, switched off or too old, or the phone has no such window at all.
        if (problem instanceof GetCredentialProviderConfigurationException || problem instanceof GetCredentialUnsupportedException) return "not-available:" + problem.getClass().getSimpleName();
        return failed(problem);
    }

    /** Only the name: the message could hold something about the player. */
    private static String failed(Throwable problem) {
        return "failed:" + problem.getClass().getSimpleName();
    }
}
