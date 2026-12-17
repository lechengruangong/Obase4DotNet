#!/usr/bin/env python3
"""解析 trx 测试结果并写入 GitHub Actions Job Summary,失败时列出失败用例."""
import glob
import os
import sys
import xml.etree.ElementTree as ET


def main():
    files = sorted(glob.glob('**/test-results.trx', recursive=True))
    total = passed = failed = skipped = 0
    failed_cases = []

    for path in files:
        try:
            root = ET.parse(path).getroot()
        except ET.ParseError:
            continue
        for element in root.iter():
            tag = element.tag.split('}')[-1]
            if tag == 'Counters':
                total += int(element.get('total') or 0)
                passed += int(element.get('passed') or 0)
                failed += int(element.get('failed') or 0)
                skipped += int(element.get('notExecuted') or 0)
            elif tag == 'UnitTestResult' and (element.get('outcome') or '').lower() == 'failed':
                failed_cases.append(element.get('testName') or '(unknown)')

    lines = ['## 测试结果', '']
    if not files:
        lines.append('未找到 trx 测试结果文件。')
    else:
        lines.extend([
            '| 运行 | 通过 | 失败 | 跳过 |',
            '|---|---|---|---|',
            '| {0} | {1} | {2} | {3} |'.format(total, passed, failed, skipped),
        ])
        if failed_cases:
            lines.extend(['', '### 失败用例', ''])
            lines.extend('- `{0}`'.format(name) for name in failed_cases[:50])
            if len(failed_cases) > 50:
                lines.append('- 其余 {0} 个失败用例省略'.format(len(failed_cases) - 50))

    text = '\n'.join(lines) + '\n'
    summary = os.environ.get('GITHUB_STEP_SUMMARY')
    if summary:
        with open(summary, 'a', encoding='utf-8') as stream:
            stream.write(text)
    sys.stdout.write(text)


if __name__ == '__main__':
    main()
