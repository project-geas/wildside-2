# SPDX-License-Identifier: AGPL-3.0-only
"""Release preconditions and provenance; never export a player."""
import importlib.util
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location('wild2_release', Path(__file__).resolve().parents[2] / 'tools/release.py')
release_module = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(release_module)


class ReleasePreflightTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        (self.root / 'global.json').write_text(json.dumps({'sdk': {'version': '10.0.403', 'rollForward': 'latestPatch'}}))
        self.release = release_module.DesktopRelease.__new__(release_module.DesktopRelease)
        self.release.root = self.root
        self.release.cache = self.root / 'cache'
        self.release.args = SimpleNamespace(target='windows-x64', version='development', output=str(self.root / 'player'))

    def tool(self, name):
        return '/tools/' + name

    def resolver(self, command, **kwargs):
        self.assertEqual(Path(kwargs['cwd']), self.root)
        self.assertEqual(command[1:], ['--version'])
        return subprocess.CompletedProcess(command, 0, '10.0.403\n', '')

    def test_reports_all_missing_windows_requirements_before_prepare_or_output(self):
        with patch.object(release_module.platform, 'system', return_value='Windows'), \
             patch.object(release_module.shutil, 'which', return_value=None), \
             patch.object(self.release, 'prepare') as prepare:
            with self.assertRaises(RuntimeError) as failure:
                self.release.build()
        message = str(failure.exception)
        for expected in ('10.0.403', 'dotnet'):
            self.assertIn(expected, message)
        prepare.assert_not_called()
        self.assertFalse(Path(self.release.args.output).exists())

    def test_sdk_resolver_enforces_global_json_and_reports_installed_versions(self):
        def incompatible(command, **kwargs):
            self.assertEqual(Path(kwargs['cwd']), self.root)
            return subprocess.CompletedProcess(command, 1 if command[-1] == '--version' else 0,
                                               '' if command[-1] == '--version' else '8.0.421 [SDKs]\n10.0.301 [SDKs]\n', '')
        with patch.object(release_module.platform, 'system', return_value='Windows'), \
             patch.object(release_module.shutil, 'which', side_effect=self.tool), \
             patch.object(release_module.subprocess, 'run', side_effect=incompatible):
            with self.assertRaisesRegex(RuntimeError, r'10\.0\.403.*8\.0\.421, 10\.0\.301'):
                self.release.preflight(managed=True)

    def test_zip_sources_do_not_require_git_and_record_unknown_provenance(self):
        with patch.object(release_module.platform, 'system', return_value='Windows'), \
             patch.object(release_module.shutil, 'which', return_value=None) as which, \
             patch.object(release_module.subprocess, 'run') as run:
            identity = self.release.preflight(source=True)
        self.assertEqual(identity, {'game_source': 'archive', 'game_commit': None, 'game_worktree_dirty': None})
        which.assert_not_called()
        run.assert_not_called()

    def test_git_checkouts_require_readable_metadata_up_front(self):
        (self.root / '.git').mkdir()
        with patch.object(release_module.platform, 'system', return_value='Windows'), \
             patch.object(release_module.shutil, 'which', return_value=None):
            with self.assertRaisesRegex(RuntimeError, 'Install Git'):
                self.release.preflight(source=True)
        with patch.object(release_module.platform, 'system', return_value='Windows'), \
             patch.object(release_module.shutil, 'which', side_effect=self.tool), \
             patch.object(release_module.subprocess, 'run', return_value=subprocess.CompletedProcess([], 128, '', 'bad metadata')):
            with self.assertRaisesRegex(RuntimeError, 'Repair the checkout'):
                self.release.preflight(source=True)

    def test_real_checkout_revision_and_dirty_state(self):
        git = shutil.which('git')
        if not git:
            self.skipTest('Git unavailable; source-ZIP mode is tested independently')
        subprocess.run([git, 'init', '-q', str(self.root)], check=True)
        subprocess.run([git, '-C', str(self.root), 'add', 'global.json'], check=True)
        subprocess.run([git, '-C', str(self.root), '-c', 'user.name=Fixture', '-c', 'user.email=fixture@example.invalid',
                        '-c', 'commit.gpgsign=false', 'commit', '-qm', 'Deliberate input'], check=True)
        expected = subprocess.check_output([git, '-C', str(self.root), 'rev-parse', 'HEAD'], text=True).strip()
        with patch.object(release_module.platform, 'system', return_value='Windows'):
            clean = self.release.preflight(source=True)
            (self.root / 'local-change').write_text('deliberate input')
            dirty = self.release.preflight(source=True)
        self.assertEqual(clean, {'game_source': 'git', 'game_commit': expected, 'game_worktree_dirty': False})
        self.assertEqual(dirty, {**clean, 'game_worktree_dirty': True})

    def test_wrong_host_and_nonempty_output_fail_before_export(self):
        with patch.object(release_module.platform, 'system', return_value='Linux'):
            with self.assertRaisesRegex(RuntimeError, 'native host'):
                self.release.preflight()
        output = Path(self.release.args.output)
        output.mkdir()
        (output / 'keep').write_text('existing output')
        with patch.object(self.release, 'prepare') as prepare:
            with self.assertRaisesRegex(RuntimeError, 'empty output directory'):
                self.release.build()
        prepare.assert_not_called()
        self.assertEqual((output / 'keep').read_text(), 'existing output')

    def test_the_five_release_targets_are_the_ones_the_project_publishes(self):
        self.assertEqual(set(release_module.DesktopRelease.TARGETS),
                         {'linux-x64', 'windows-x64', 'macos-universal', 'android-arm64', 'ios-arm64'})
        for target, (preset, platform_name, arch, executable) in release_module.DesktopRelease.TARGETS.items():
            self.assertTrue(preset, f'{target} names a Godot export preset')
            self.assertIn(platform_name, release_module.DesktopRelease.NATIVE_SUFFIX)
            self.assertTrue(arch)
            self.assertTrue(executable)

    def test_each_preset_names_a_platform_the_project_exports(self):
        presets = Path(__file__).resolve().parents[2] / 'export_presets.cfg'
        names = [line.split('=', 1)[1].strip().strip('"') for line in presets.read_text().splitlines()
                 if line.startswith('name=')]
        for target, (preset, _, _, _) in release_module.DesktopRelease.TARGETS.items():
            self.assertIn(preset, names, f'{target} has no export preset named {preset}')

    def test_the_release_excludes_the_tests_the_tools_and_the_disc_images(self):
        presets = (Path(__file__).resolve().parents[2] / 'export_presets.cfg').read_text()
        for excluded in ('tests/*', 'tools/*', '*.iso', '*.bin', '*.cue', '*.chd', '*.img'):
            self.assertIn(excluded, presets, f'the export filter does not exclude {excluded}')

    def test_the_audit_refuses_a_package_that_carries_the_discs_content(self):
        output = self.root / 'player'
        output.mkdir()
        # A file whose bytes are one of the retail digests is the disc's own content and may not travel.
        stolen = b'the retail executable, byte for byte'
        digest = hashlib.sha256(stolen).hexdigest()
        catalog = {'1': {'files': {'EXE/WILDARM2.EXE': digest}, 'streams': {}}}
        (self.root / 'gameplay/installation').mkdir(parents=True)
        (self.root / 'gameplay/installation/retail_digests.json').write_text(json.dumps(catalog))
        self.release.engine = self.root / 'addons/wol_engine'
        self.release.sdk = self.release.engine / 'platforms/windows-x64'
        self.release.native_platform, self.release.arch = 'windows', 'x86_64'
        for name in ('managed/Release', 'portable/Release', '.dependencies/godot-api/api/Release'):
            (self.release.sdk / name).mkdir(parents=True)
        (self.release.sdk / 'managed/Release/WolEngine.dll').write_bytes(b'engine')
        (self.release.sdk / 'portable/Release/WolEngine.Core.dll').write_bytes(b'core')
        (self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').write_bytes(b'sharp')
        (output / 'stolen.data').write_bytes(stolen)
        with self.assertRaisesRegex(RuntimeError, 'Retail disc content'):
            self.release.audit(output)

    def test_the_audit_refuses_a_package_that_carries_the_discs_files(self):
        catalog = {'1': {'files': {'EXE/WILDARM2.EXE': 'f' * 64}, 'streams': {}}}
        (self.root / 'gameplay/installation').mkdir(parents=True)
        (self.root / 'gameplay/installation/retail_digests.json').write_text(json.dumps(catalog))
        self.release.engine = self.root / 'addons/wol_engine'
        self.release.sdk = self.release.engine / 'platforms/windows-x64'
        self.release.native_platform, self.release.arch = 'windows', 'x86_64'
        for name in ('managed/Release', 'portable/Release', '.dependencies/godot-api/api/Release'):
            (self.release.sdk / name).mkdir(parents=True)
        (self.release.sdk / 'managed/Release/WolEngine.dll').write_bytes(b'engine')
        (self.release.sdk / 'portable/Release/WolEngine.Core.dll').write_bytes(b'core')
        (self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').write_bytes(b'sharp')
        output = self.root / 'player'
        output.mkdir()
        # The disc's own file name is enough: the package may not carry it at all.
        (output / 'WILDARM2.EXE').write_bytes(b'not the retail bytes, but the name')
        with self.assertRaisesRegex(RuntimeError, 'Retail disc file'):
            self.release.audit(output)

    def test_the_players_own_executable_is_not_the_discs(self):
        # The retail disc carries executables, so the audit cannot forbid the suffix: the player's
        # own executable is one, and it must pass.
        catalog = {'1': {'files': {'EXE/WILDARM2.EXE': 'f' * 64}, 'streams': {}}}
        (self.root / 'gameplay/installation').mkdir(parents=True)
        (self.root / 'gameplay/installation/retail_digests.json').write_text(json.dumps(catalog))
        self.release.engine = self.root / 'addons/wol_engine'
        self.release.sdk = self.release.engine / 'platforms/windows-x64'
        self.release.native_platform, self.release.arch = 'windows', 'x86_64'
        for name in ('managed/Release', 'portable/Release', '.dependencies/godot-api/api/Release'):
            (self.release.sdk / name).mkdir(parents=True)
        (self.release.sdk / 'managed/Release/WolEngine.dll').write_bytes(b'engine')
        (self.release.sdk / 'portable/Release/WolEngine.Core.dll').write_bytes(b'core')
        (self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').write_bytes(b'sharp')
        output = self.root / 'player'
        output.mkdir()
        (output / 'ProjectWild2.exe').write_bytes(b'the player')
        (output / 'Wild2.pck').write_bytes(b'pack')
        (output / 'GodotSharp.dll').write_bytes((self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').read_bytes())
        (output / 'WolEngine.dll').write_bytes((self.release.sdk / 'managed/Release/WolEngine.dll').read_bytes())
        (output / 'WolEngine.Core.dll').write_bytes((self.release.sdk / 'portable/Release/WolEngine.Core.dll').read_bytes())
        self.release.audit(output)

    def test_the_audit_refuses_a_package_that_carries_the_sources(self):
        catalog = {'1': {'files': {}, 'streams': {}}}
        (self.root / 'gameplay/installation').mkdir(parents=True)
        (self.root / 'gameplay/installation/retail_digests.json').write_text(json.dumps(catalog))
        self.release.engine = self.root / 'addons/wol_engine'
        self.release.sdk = self.release.engine / 'platforms/windows-x64'
        self.release.native_platform, self.release.arch = 'windows', 'x86_64'
        for name in ('managed/Release', 'portable/Release', '.dependencies/godot-api/api/Release'):
            (self.release.sdk / name).mkdir(parents=True)
        (self.release.sdk / 'managed/Release/WolEngine.dll').write_bytes(b'engine')
        (self.release.sdk / 'portable/Release/WolEngine.Core.dll').write_bytes(b'core')
        (self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').write_bytes(b'sharp')
        output = self.root / 'player'
        output.mkdir()
        (output / 'FieldActors.cs').write_text('public class FieldActors { }')
        with self.assertRaisesRegex(RuntimeError, 'C# source in player'):
            self.release.audit(output)

    def test_a_clean_package_passes_the_audit(self):
        catalog = {'1': {'files': {'EXE/WILDARM2.EXE': 'f' * 64}, 'streams': {}}}
        (self.root / 'gameplay/installation').mkdir(parents=True)
        (self.root / 'gameplay/installation/retail_digests.json').write_text(json.dumps(catalog))
        self.release.engine = self.root / 'addons/wol_engine'
        self.release.sdk = self.release.engine / 'platforms/windows-x64'
        self.release.native_platform, self.release.arch = 'windows', 'x86_64'
        for name in ('managed/Release', 'portable/Release', '.dependencies/godot-api/api/Release'):
            (self.release.sdk / name).mkdir(parents=True)
        (self.release.sdk / 'managed/Release/WolEngine.dll').write_bytes(b'engine')
        (self.release.sdk / 'portable/Release/WolEngine.Core.dll').write_bytes(b'core')
        (self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').write_bytes(b'sharp')
        output = self.root / 'player'
        output.mkdir()
        (output / 'Wild2.dll').write_bytes(b'game')
        (output / 'Wild2.pck').write_bytes(b'pack')
        (output / 'GodotSharp.dll').write_bytes((self.release.sdk / '.dependencies/godot-api/api/Release/GodotSharp.dll').read_bytes())
        (output / 'WolEngine.dll').write_bytes((self.release.sdk / 'managed/Release/WolEngine.dll').read_bytes())
        (output / 'WolEngine.Core.dll').write_bytes((self.release.sdk / 'portable/Release/WolEngine.Core.dll').read_bytes())
        self.release.audit(output)

    def test_the_player_verifies_its_own_package(self):
        startup = Path(__file__).resolve().parents[2] / 'scenes/startup/Startup.cs'
        text = startup.read_text()
        self.assertIn('--verify-package', text)
        self.assertIn('PACKAGE_OK', text)

    def test_the_release_notes_name_the_two_discs_the_game_needs(self):
        distribution = Path(__file__).resolve().parents[2] / 'distribution'
        notes = (distribution / 'RELEASE-NOTES.txt').read_text()
        for expected in ('SCUS-944.84', 'SCUS-944.98'):
            self.assertIn(expected, notes)


if __name__ == '__main__':
    unittest.main()
