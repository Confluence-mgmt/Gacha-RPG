// The private folder of the app on iOS. Called from App/PhoneFolder.cs. Our own code, Apple's documented calls:
// developer.apple.com/documentation/foundation/urlresourcekey/isexcludedfrombackupkey
//
// Library/Application Support and not Library/Caches: iOS empties Caches when it needs room, and here lie requests that wait for their answer.
// It is in the backup, so this one folder is marked as left out, with all that lies in it. At each start, since some file operations take the mark away.
// It compiles with and without ARC: Unity decides that, not we.
#import <Foundation/Foundation.h>
#include <string.h>

extern "C" {

// Null: there is none, or it cannot be left out of the backup. Unity frees what it gets here.
const char *GamePhoneFolder(void)
{
    @autoreleasepool {
        NSString *support = [NSSearchPathForDirectoriesInDomains(NSApplicationSupportDirectory, NSUserDomainMask, YES) firstObject];
        if (support == nil) return NULL;
        NSURL *folder = [NSURL fileURLWithPath:[support stringByAppendingPathComponent:@"kept"] isDirectory:YES];
        if (![[NSFileManager defaultManager] createDirectoryAtURL:folder withIntermediateDirectories:YES attributes:nil error:nil]) return NULL;
        if (![folder setResourceValue:@YES forKey:NSURLIsExcludedFromBackupKey error:nil]) return NULL;
        return strdup([folder fileSystemRepresentation]);
    }
}

}
