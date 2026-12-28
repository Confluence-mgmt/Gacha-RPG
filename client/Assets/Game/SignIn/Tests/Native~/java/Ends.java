// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
import android.app.Activity;
import android.os.Bundle;
import android.os.CancellationSignal;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.PasswordCredential;
import androidx.credentials.exceptions.*;
import com.game.signin.GoogleSignIn;
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import java.util.function.Consumer;

/** Ends the window of Google in every way and prints what GoogleSignIn.java makes of it. SignInBuildTests.cs knows what is right. */
public final class Ends {
    private static CredentialManagerCallback<GetCredentialResponse, GetCredentialException> callback;
    private static CancellationSignal signal;
    private static GetSignInWithGoogleOption option;

    public static void main(String[] arguments) {
        CredentialManager.NOW[0] = (context, request, cancel, executor, back) -> {
            option = (GetSignInWithGoogleOption) request.option;
            signal = cancel;
            callback = back;
        };
        say("before");
        open();
        say("waits");
        System.out.println("fact asked = " + option.nonce + " for " + option.serverClientId);

        got("good", google("a.b.c"));
        got("password", new PasswordCredential());
        got("other type", new CustomCredential("something.else", new Bundle("a.b.c")));
        got("broken data", google(null));
        wrong("cancelled", new GetCredentialCancellationException("activity is cancelled by the user."));
        wrong("reauth", new GetCredentialCancellationException("[16] Account reauth failed."));
        wrong("no account", new NoCredentialException("someone@example.com"));
        wrong("no play", new GetCredentialProviderConfigurationException("no provider"));
        wrong("unsupported", new GetCredentialUnsupportedException("no"));
        wrong("interrupted", new GetCredentialInterruptedException("7: "));
        wrong("unknown", new GetCredentialUnknownException("someone@example.com"));

        open();
        GoogleSignIn.close();
        say("closed");
        System.out.println("fact close cancels = " + signal.isCanceled());
        callback.onResult(new GetCredentialResponse(google("a.b.c")));
        say("late after close");

        open();
        CredentialManagerCallback<GetCredentialResponse, GetCredentialException> first = callback;
        open();
        first.onResult(new GetCredentialResponse(google("of.the.first")));
        say("late of the first");
        callback.onResult(new GetCredentialResponse(google("a.b.c")));
        say("second");

        CredentialManager.NOW[0] = (context, request, cancel, executor, back) -> {
            throw new IllegalStateException("someone@example.com");
        };
        open();
        say("throws");
        CredentialManager.NOW[0] = (context, request, cancel, executor, back) -> {
            throw new NoClassDefFoundError("x");
        };
        open();
        say("library missing");
    }

    private static Credential google(String token) {
        return new CustomCredential(GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL, new Bundle(token));
    }

    private static void open() {
        GoogleSignIn.open(new Activity(), "the-client", "the-nonce");
    }

    private static void got(String name, Credential credential) {
        ends(name, back -> back.onResult(new GetCredentialResponse(credential)));
    }

    private static void wrong(String name, GetCredentialException problem) {
        ends(name, back -> back.onError(problem));
    }

    private static void ends(String name, Consumer<CredentialManagerCallback<GetCredentialResponse, GetCredentialException>> how) {
        open();
        how.accept(callback);
        say(name);
    }

    private static void say(String name) {
        System.out.println(name + " = " + GoogleSignIn.state());
    }
}
