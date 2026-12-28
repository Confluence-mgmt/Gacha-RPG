package android.system;

import android.content.ContentResolver;
import java.io.FileDescriptor;

public final class Os {
    public static void fsync(FileDescriptor file) throws ErrnoException {
        if (ContentResolver.place.equals("full")) throw new ErrnoException(OsConstants.ENOSPC);
    }
}
