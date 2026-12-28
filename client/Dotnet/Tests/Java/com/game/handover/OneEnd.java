package com.game.handover;

import android.app.Activity;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.SystemClock;
import java.io.File;
import java.util.concurrent.TimeUnit;

/**
 * Plays Android and the player around the real HandOverActivity.java, one way through it: java OneEnd (folder) (way) (place). The private file is
 * folder/export/data.json, the document of the player folder/document. The last line says how it ended. Started by HandOverJavaTests.cs.
 */
public final class OneEnd {
    private static final Uri DOCUMENT = Uri.parse("content://place/document");

    public static void main(String[] arguments) throws Exception {
        File folder = new File(arguments[0]);
        Context.privateFolder = folder;
        ContentResolver.document = new File(folder, "document");
        ContentResolver.place = arguments[2];
        HandOverActivity window = new HandOverActivity();
        switch (arguments[1]) {
            case "chosen":
                begin(window);
                window.onActivityResult(1, Activity.RESULT_OK, new Intent(DOCUMENT));
                break;
            case "cancelled":
                begin(window);
                window.onActivityResult(1, Activity.RESULT_CANCELED, null);
                break;
            case "no-document":
                begin(window);
                window.onActivityResult(1, Activity.RESULT_OK, new Intent(Uri.parse("file:///data/somewhere")));
                break;
            case "swept":
                begin(window);
                window.finish();
                window.onDestroy();
                break;
            case "closed-while-writing":
                begin(window);
                window.onActivityResult(1, Activity.RESULT_OK, new Intent(DOCUMENT));
                ContentResolver.Opened.await();
                HandOverActivity.close();
                Activity.Main.take().run();
                say("meanwhile");
                ContentResolver.GoOn.countDown();
                break;
            case "never-there":
                HandOverActivity.open(new Activity(), "data.json");
                say("meanwhile");
                SystemClock.now += 10_001;
                break;
            case "anew-then-chosen": // the app ended while the player chose, and Android made the window anew
                again(window, null);
                say("meanwhile");
                window.onActivityResult(1, Activity.RESULT_OK, new Intent(DOCUMENT));
                break;
            case "anew-while-writing": // it ended in the middle of writing
                again(window, DOCUMENT.toString());
                break;
            default: throw new IllegalArgumentException(arguments[1]);
        }
        // As the thread of the windows does, until the window goes.
        while (!window.isFinishing() && !arguments[1].equals("never-there")) {
            Runnable next = Activity.Main.poll(20, TimeUnit.SECONDS);
            if (next == null) throw new IllegalStateException("the window never went");
            next.run();
        }
        window.onDestroy();
        say("end");
    }

    private static void begin(HandOverActivity window) {
        HandOverActivity.open(new Activity(), "data.json");
        window.intent = Activity.started;
        window.onCreate(null);
        if (window.asked == null) throw new IllegalStateException("nobody was asked");
    }

    private static void again(HandOverActivity window, String target) {
        Bundle before = new Bundle();
        before.putString("target", target);
        window.intent = new Intent("").putExtra("name", "data.json");
        window.onCreate(before);
    }

    private static void say(String when) { System.out.println(when + ": " + HandOverActivity.state()); }
}
