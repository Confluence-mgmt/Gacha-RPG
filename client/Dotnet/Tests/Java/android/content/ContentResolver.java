package android.content;

import android.database.Cursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import java.io.File;
import java.io.IOException;
import java.util.concurrent.CountDownLatch;

/** The place that the player chose: one document in it, which is there already, as Android makes it before it answers. */
public class ContentResolver {
    public static final String SCHEME_CONTENT = "content";
    public static File document;
    /** fine, no-wt, slow, full, ends (the app, in the middle), short (the disk kept less than it took), pipe, broken-pipe */
    public static String place = "fine";
    public static final CountDownLatch Opened = new CountDownLatch(1), GoOn = new CountDownLatch(1);

    public ParcelFileDescriptor openFileDescriptor(Uri what, String mode) throws IOException {
        // "w" leaves the end of a longer document, as many places do.
        if (place.equals("no-wt") && mode.contains("t")) throw new UnsupportedOperationException("mode " + mode);
        ParcelFileDescriptor file = new ParcelFileDescriptor(document, mode.contains("t"));
        if (place.equals("slow")) {
            Opened.countDown();
            try { GoOn.await(); } catch (InterruptedException e) { throw new IOException(e); }
        }
        return file;
    }

    public Cursor query(Uri what, String[] columns, String a, String[] b, String c) { return new Cursor(document.length()); }
}
