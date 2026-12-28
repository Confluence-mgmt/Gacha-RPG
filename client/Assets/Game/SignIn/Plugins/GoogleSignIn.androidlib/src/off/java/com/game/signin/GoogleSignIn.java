package com.game.signin;

import android.app.Activity;

/** What the app has while the switch in build.gradle is off: the same class, without anything of Google. */
public final class GoogleSignIn {
    private GoogleSignIn() {}

    public static boolean isHere() {
        return false;
    }

    public static void open(Activity from, String serverClientId, String nonce) {}

    public static String state() {
        return "not-available:switched off";
    }

    public static void close() {}
}
