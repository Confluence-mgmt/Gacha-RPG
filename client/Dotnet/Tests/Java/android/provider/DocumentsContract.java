package android.provider;

import android.content.ContentResolver;
import android.net.Uri;

public final class DocumentsContract {
    public static boolean deleteDocument(ContentResolver resolver, Uri document) { return ContentResolver.document.delete(); }
}
