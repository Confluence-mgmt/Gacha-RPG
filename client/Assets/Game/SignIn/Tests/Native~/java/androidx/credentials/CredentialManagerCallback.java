// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package androidx.credentials;

public interface CredentialManagerCallback<R, E> {
    void onResult(R result);

    void onError(E e);
}
