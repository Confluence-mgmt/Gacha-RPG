package android.os;

import android.content.ContentResolver;
import java.io.Closeable;
import java.io.File;
import java.io.FileDescriptor;
import java.io.IOException;
import java.io.RandomAccessFile;

/** A real file behind it. */
public class ParcelFileDescriptor implements Closeable {
    private final RandomAccessFile file;

    public ParcelFileDescriptor(File what, boolean empty) throws IOException {
        file = new RandomAccessFile(what, "rw");
        if (empty) file.setLength(0);
    }

    public FileDescriptor getFileDescriptor() {
        if (ContentResolver.place.equals("ends")) {
            // The first bytes are there, and Android takes the memory of the app.
            try { file.write("half".getBytes()); } catch (IOException e) { throw new IllegalStateException(e); }
            Runtime.getRuntime().halt(9);
        }
        try { return file.getFD(); } catch (IOException e) { throw new IllegalStateException(e); }
    }

    public long getStatSize() {
        if (ContentResolver.place.endsWith("pipe")) return -1;
        try { return ContentResolver.place.equals("short") ? file.length() - 1 : file.length(); } catch (IOException e) { return -1; }
    }

    public void checkError() throws IOException {
        if (ContentResolver.place.equals("broken-pipe")) throw new IOException("the other side has broken off");
    }

    public void closeWithError(String why) throws IOException { file.close(); }
    @Override public void close() throws IOException { file.close(); }
}
