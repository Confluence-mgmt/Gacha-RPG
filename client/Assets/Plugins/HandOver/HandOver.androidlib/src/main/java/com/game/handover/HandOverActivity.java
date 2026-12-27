package com.game.handover;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.os.ParcelFileDescriptor;
import android.os.SystemClock;
import android.provider.DocumentsContract;
import android.provider.OpenableColumns;
import android.system.ErrnoException;
import android.system.Os;
import android.system.OsConstants;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;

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

    // Asked by the thread of the game, changed by that of the window and by the writing one: only under the lock of this class.
    private static String state = "";
    private static long openedAt;
    private static HandOverActivity live;
    private static boolean writing;

    private String target;
    /** It said how it ended. What still comes to this window is of no matter: the next file may lie there already, under the same name. */
    private boolean told;

    /** Only this app can read it, and Android puts nothing of it into a backup. Not Unity's persistentDataPath: that is a public folder. */
    public static String folder(Context context) {
        return new File(context.getNoBackupFilesDir(), "export").getPath();
    }

    /** The file lies in the folder already. The player sees its name and can change it. Only when state() is not "open". */
    public static synchronized void open(Activity from, String name) {
        openedAt = SystemClock.elapsedRealtime();
        state = OPEN;
        try {
            from.startActivity(new Intent(from, HandOverActivity.class).putExtra(NAME, name));
        } catch (RuntimeException e) {
            state = FAILED;
        }
    }

    /** "open" until it is over, then what came of it. Empty: there was none since the app was started. */
    public static synchronized String state() {
        // Android may refuse to start a window without a word. The game would wait for ever.
        if (state.equals(OPEN) && live == null && !writing && SystemClock.elapsedRealtime() - openedAt > STARTS_WITHIN_MS) state = FAILED;
        return state;
    }

    /**
     * The file belongs to somebody else now: away with the window. What the player has already said yes to is written to its end, and
     * so long state() stays "open": nothing new is handed over beside it.
     */
    public static synchronized void close() {
        HandOverActivity now = live;
        if (now != null) now.runOnUiThread(() -> now.end(CANCELLED));
    }

    @Override
    protected void onCreate(Bundle before) {
        super.onCreate(before);
        synchronized (HandOverActivity.class) {
            live = this;
            if (before != null && !writing && before.getString(TARGET) == null) state = OPEN;
        }
        if (before == null) {
            if (file().exists()) ask();
            else end(CANCELLED); // the game wanted it away before the window was there
            return;
        }
        // Android made this window anew. The answer of the other one comes to onActivityResult, or it came already and the app ended while it wrote.
        target = before.getString(TARGET);
        if (target != null) write(Uri.parse(target));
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
        if (request != ASK) return;
        if (result != RESULT_OK || data == null || data.getData() == null) end(CANCELLED);
        else write(data.getData());
    }

    @Override
    protected void onSaveInstanceState(Bundle to) {
        super.onSaveInstanceState(to);
        to.putString(TARGET, target);
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        // Swept away, as by a tap on the icon of the game. Without isFinishing Android only takes the memory and brings the window back.
        if (isFinishing()) end(CANCELLED);
        synchronized (HandOverActivity.class) {
            if (live == this) live = null;
        }
    }

    /** Not on the thread of the window: the place may be a disk in the network. */
    private void write(Uri to) {
        // An answer that names a file and no document could lead anywhere, also into our own folders.
        if (!ContentResolver.SCHEME_CONTENT.equals(to.getScheme())) {
            end(FAILED);
            return;
        }
        File from = file();
        synchronized (HandOverActivity.class) {
            if (told || writing) return; // made anew while it writes: that one ends this window too
            if (!from.exists() && target != null) {
                told = true; // it was written already, or the game cleared up
                finish();
                return;
            }
            writing = true;
            state = OPEN;
        }
        target = to.toString();
        ContentResolver resolver = getApplicationContext().getContentResolver();
        new Thread(() -> {
            String said = copy(resolver, from, to);
            synchronized (HandOverActivity.class) {
                // All at once, and the state too: nobody can begin with the next file before this one is through.
                from.delete();
                writing = false;
                state = said;
                HandOverActivity now = live;
                if (now == null) return;
                now.runOnUiThread(() -> {
                    now.told = true;
                    now.finish();
                });
            }
        }, "hand-over").start();
    }

    /**
     * KEPT only when the place has all of it and nothing else. "wt" empties a document that the player chose to write over: "w" leaves the
     * end of a longer one. A place that does not know "wt" has to refuse it (DocumentsProvider.openDocument), and then it did not work.
     */
    private static String copy(ContentResolver resolver, File from, Uri to) {
        boolean opened = false;
        try (InputStream in = new FileInputStream(from);
             ParcelFileDescriptor place = resolver.openFileDescriptor(to, "wt")) {
            if (place == null) throw new IOException("nothing to write into");
            opened = true;
            try {
                fill(place, in);
            } catch (IOException | RuntimeException e) {
                place.closeWithError("not whole"); // so that a cloud drive does not take the half for the whole
                throw e;
            }
            return KEPT;
        } catch (IOException | RuntimeException e) {
            // Half a file looks like a whole one. An older one of the player that was not touched stays.
            if (opened || isEmpty(resolver, to)) {
                try {
                    DocumentsContract.deleteDocument(resolver, to);
                } catch (Exception cannot) {
                    // It stays with the player, who is told that it did not work.
                }
            }
            return isFull(e) ? FULL : FAILED;
        }
    }

    private static void fill(ParcelFileDescriptor place, InputStream in) throws IOException {
        FileOutputStream out = new FileOutputStream(place.getFileDescriptor());
        byte[] part = new byte[1 << 16];
        long all = 0;
        for (int n; (n = in.read(part)) > 0; all += n) out.write(part, 0, n);
        // Of a file on a disk we can see how long it is now, and a full one may say so only here. Of a pipe to a cloud drive we cannot:
        // there we hear only when the other side has broken off.
        if (place.getStatSize() < 0) {
            place.checkError();
            return;
        }
        try {
            Os.fsync(place.getFileDescriptor());
        } catch (ErrnoException e) {
            if (e.errno != OsConstants.EINVAL) throw new IOException(e); // EINVAL: this place has no such thing
        }
        if (place.getStatSize() != all) throw new IOException("not whole");
    }

    /** True only when the place says so. */
    private static boolean isEmpty(ContentResolver resolver, Uri document) {
        try (Cursor row = resolver.query(document, new String[] {OpenableColumns.SIZE}, null, null, null)) {
            return row != null && row.moveToFirst() && !row.isNull(0) && row.getLong(0) == 0;
        } catch (RuntimeException e) {
            return false;
        }
    }

    private static boolean isFull(Throwable problem) {
        for (Throwable at = problem; at != null; at = at.getCause())
            if (at instanceof ErrnoException && (((ErrnoException) at).errno == OsConstants.ENOSPC || ((ErrnoException) at).errno == OsConstants.EDQUOT)) return true;
        return false;
    }

    /** Without a file in any place. First the file goes, then it is said. While it writes, the writing one says it. */
    private void end(String said) {
        synchronized (HandOverActivity.class) {
            if (told || writing) return;
            told = true;
            if (live == this) {
                file().delete();
                state = said;
            }
        }
        finishActivity(ASK);
        finish();
    }

    private File file() {
        return new File(folder(this), new File(getIntent().getStringExtra(NAME)).getName());
    }
}
