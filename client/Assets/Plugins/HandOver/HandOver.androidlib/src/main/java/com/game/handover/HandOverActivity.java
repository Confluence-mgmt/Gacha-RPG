package com.game.handover;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.SystemClock;
import android.provider.DocumentsContract;
import android.system.ErrnoException;
import android.system.OsConstants;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * Android's own window that asks where to put a file, and the writing into the place that the player chose. Called from
 * HandOver/Phone/AndroidWindow.cs. Our own code after developer.android.com/training/data-storage/shared/documents-files.
 *
 * It is a window of its own, without anything to see, and not a part of Unity's: Android ends the app while the player chooses when it
 * needs the memory, and then starts this window again by itself, without Unity, and brings it the answer. So the file still arrives.
 *
 * Whatever happens, the file in the private folder is gone when this is over. Nothing is thrown at the caller, and nothing is logged.
 */
public final class HandOverActivity extends Activity {
    private static final String NAME = "name";
    private static final String TARGET = "target";
    private static final int ASK = 1;
    private static final long STARTS_WITHIN_MS = 10_000;

    // The words that PhoneAnswers.cs knows.
    private static final String OPEN = "open";
    private static final String KEPT = "kept";
    private static final String CANCELLED = "cancelled";
    private static final String FULL = "full";
    private static final String FAILED = "failed";

    private static volatile String state = "";
    private static volatile long openedAt;
    private static volatile HandOverActivity live;
    private static volatile Thread writer;

    private String target;

    /** Only this app can read it, and Android puts nothing of it into a backup. Not Unity's persistentDataPath: that is a public folder. */
    public static String folder(Context context) {
        return new File(context.getNoBackupFilesDir(), "export").getPath();
    }

    /** The file lies in the folder already. The player sees its name and can change it. */
    public static void open(Activity from, String name) {
        openedAt = SystemClock.elapsedRealtime();
        state = OPEN;
        try {
            from.startActivity(new Intent(from, HandOverActivity.class).putExtra(NAME, name));
        } catch (RuntimeException e) {
            state = FAILED;
        }
    }

    /** "open" until it is over, then what came of it. Empty: there was none since the app was started. */
    public static String state() {
        // Android may refuse to start a window without a word. The game would wait for ever.
        if (state.equals(OPEN) && live == null && writer == null && SystemClock.elapsedRealtime() - openedAt > STARTS_WITHIN_MS) state = FAILED;
        return state;
    }

    /** The file belongs to somebody else now: away with the window. What the player has already said yes to is written to its end. */
    public static void close() {
        HandOverActivity now = live;
        if (now != null) now.runOnUiThread(() -> { if (writer == null) now.end(CANCELLED); });
    }

    @Override
    protected void onCreate(Bundle before) {
        super.onCreate(before);
        live = this;
        if (before == null) {
            ask();
            return;
        }
        // Android made this window anew. The answer of the other one comes to onActivityResult, or it came already and the app ended while it wrote.
        target = before.getString(TARGET);
        if (writer != null) return;
        if (target == null) state = OPEN;
        else if (file().exists()) write(Uri.parse(target), true);
        else finish();
    }

    private void ask() {
        try {
            startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT)
                    .addCategory(Intent.CATEGORY_OPENABLE)
                    .setType("application/json")
                    .putExtra(Intent.EXTRA_TITLE, file().getName()), ASK);
        } catch (ActivityNotFoundException e) {
            end(FAILED);
        }
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request != ASK || writer != null) return;
        if (result != RESULT_OK || data == null || data.getData() == null) end(CANCELLED);
        else write(data.getData(), false);
    }

    @Override
    protected void onSaveInstanceState(Bundle to) {
        super.onSaveInstanceState(to);
        to.putString(TARGET, target);
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        if (live != this) return;
        // Swept away, as by a tap on the icon of the game. Without isFinishing Android only takes the memory and brings the window back.
        if (isFinishing() && writer == null && state.equals(OPEN)) over(file(), CANCELLED);
        live = null;
    }

    /** Not on the thread of the window: the place may be a disk in the network. */
    private void write(Uri to, boolean again) {
        state = OPEN;
        target = to.toString();
        File from = file();
        ContentResolver resolver = getApplicationContext().getContentResolver();
        Thread thread = new Thread(() -> {
            String said = copy(resolver, from, to, again);
            over(from, said);
            writer = null;
            HandOverActivity now = live;
            if (now != null) now.runOnUiThread(now::finish);
        }, "hand-over");
        writer = thread;
        thread.start();
    }

    private static String copy(ContentResolver resolver, File from, Uri to, boolean again) {
        // A second try begins at the front: "wt" empties the document first.
        try (InputStream in = new FileInputStream(from);
             OutputStream out = again ? resolver.openOutputStream(to, "wt") : resolver.openOutputStream(to)) {
            if (out == null) throw new IOException("nothing to write into");
            byte[] part = new byte[1 << 16];
            for (int n; (n = in.read(part)) > 0; ) out.write(part, 0, n);
            out.flush();
        } catch (IOException | RuntimeException e) {
            // Half a file looks like a whole one. The place is empty again, if it lets us.
            try {
                DocumentsContract.deleteDocument(resolver, to);
            } catch (Exception cannot) {
                // It stays with the player, who is told that it did not work.
            }
            return isFull(e) ? FULL : FAILED;
        }
        return KEPT;
    }

    private static boolean isFull(Throwable problem) {
        for (Throwable at = problem; at != null; at = at.getCause())
            if (at instanceof ErrnoException && (((ErrnoException) at).errno == OsConstants.ENOSPC || ((ErrnoException) at).errno == OsConstants.EDQUOT)) return true;
        return false;
    }

    private void end(String said) {
        over(file(), said);
        finishActivity(ASK);
        finish();
    }

    /** First the file goes, then it is said. */
    private static void over(File file, String said) {
        file.delete();
        state = said;
    }

    private File file() {
        return new File(folder(this), new File(getIntent().getStringExtra(NAME)).getName());
    }
}
