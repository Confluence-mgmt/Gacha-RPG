// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package android.os;

public final class Bundle {
    public final String token;

    public Bundle(String token) {
        this.token = token;
    }
}
