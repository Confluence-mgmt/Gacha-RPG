"""Runs the tests of a file side by side: these start many small programs and wait for them. Each test has a folder of its own."""
import concurrent.futures, os, sys, unittest


def flat(suite):
    return [one for group in suite for one in (flat(group) if isinstance(group, unittest.TestSuite) else [group])]


class Together(unittest.TestSuite):
    def run(self, result, debug=False):
        def one(test):
            own = unittest.TestResult()
            test.run(own)
            return own
        with concurrent.futures.ThreadPoolExecutor(os.cpu_count()) as many:
            for own in many.map(one, flat(self)):
                result.testsRun += own.testsRun
                for kind in ("failures", "errors", "skipped", "expectedFailures", "unexpectedSuccesses"): getattr(result, kind).extend(getattr(own, kind))
        return result


def main():
    loader = unittest.TestLoader()
    loader.suiteClass = Together
    unittest.main(module="__main__", testLoader=loader, argv=sys.argv)
