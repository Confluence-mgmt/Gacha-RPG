// A stand-in of ours, only for Ends.java: just what GoogleSignIn.java uses, after the makers' pages. Never in a build.
package android.app;

public class Activity extends android.content.Context {
    public final void runOnUiThread(Runnable action) {
        action.run();
    }
}
