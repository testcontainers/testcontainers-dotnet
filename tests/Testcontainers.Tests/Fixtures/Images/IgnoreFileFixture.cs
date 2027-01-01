namespace DotNet.Testcontainers.Tests.Fixtures
{
  using DotNet.Testcontainers.Images;
  using Microsoft.Extensions.Logging.Abstractions;
  using Xunit;

  public sealed class IgnoreFileFixture : TheoryData<IgnoreFile, string, bool>
  {
    public IgnoreFileFixture()
    {
      var logger = NullLogger.Instance;
      var ignoreFilesAndDirectories = new IgnoreFile(new[] { "bin/", "obj/*" }, logger);
      var ignoreRootFilesAndDirectories = new IgnoreFile(new[] { "/bin", "/obj/*" }, logger);
      var ignoreAllRootFilesAndDirectories = new IgnoreFile(new[] { "/*", "!README*.md" }, logger);
      var ignoreAllExceptRootDirectory = new IgnoreFile(new[] { "/*", "!/src" }, logger);
      var ignoreNestedFilesAndDirectories = new IgnoreFile(new[] { "/*/*" }, logger);
      var ignoreWildcardFilesAndDirectories = new IgnoreFile(new[] { ".git*", "*cache/*" }, logger);
      var ignoreRoot = new IgnoreFile(new[] { "/" }, logger);
      var ignoreNodeModules = new IgnoreFile(new[] { "node_modules" }, logger);
      var ignoreBuiltInDirectories = new IgnoreFile(new[] { "**/.idea", "**/.vs" }, logger);
      var ignoreAllFilesAndDirectories = new IgnoreFile(new[] { "*", "!README*.md" }, logger);
      var ignoreNonRecursiveFiles = new IgnoreFile(new[] { "*/temp*" }, logger);
      var ignoreNonRecursiveNestedFiles = new IgnoreFile(new[] { "*/*/temp*" }, logger);
      var ignoreRecursiveFiles = new IgnoreFile(new[] { "**/*.txt", "**/.idea", "**/.vs", "**/.git", "!**/.gitignore", "!.git/HEAD", "!.git/refs/heads/**", "src/**/lipsum.config" }, logger);
      var ignoreSingleCharacterFiles = new IgnoreFile(new[] { "temp?" }, logger);
      var ignoreExceptionFiles = new IgnoreFile(new[] { "*.md", "!README*.md", "README-secret.md" }, logger);
      var ignoreCurrentDirectory = new IgnoreFile(new[] { "./" }, logger);
      var ignoreCurrentDirectoryFilesAndDirectories = new IgnoreFile(new[] { "./bin", "src/./obj/", "src//temp", "my dir /" }, logger);
      var ignoreAllCurrentDirectoryFilesAndDirectories = new IgnoreFile(new[] { "./*", "!./README.md", "! LICENSE", "!my dir /" }, logger);
      Add(ignoreFilesAndDirectories, "bin/Debug", false);
      Add(ignoreFilesAndDirectories, "bin-old/Debug", true);
      Add(ignoreFilesAndDirectories, "obj/Debug", false);
      Add(ignoreFilesAndDirectories, "obj-old/Debug", true);
      Add(ignoreFilesAndDirectories, "README.md", true);
      Add(ignoreRootFilesAndDirectories, "bin/Debug", false);
      Add(ignoreRootFilesAndDirectories, "obj/Debug", false);
      Add(ignoreRootFilesAndDirectories, "README.md", true);
      Add(ignoreAllRootFilesAndDirectories, "bin/Debug", false);
      Add(ignoreAllRootFilesAndDirectories, "obj/Debug", false);
      Add(ignoreAllRootFilesAndDirectories, "README.md", true);
      Add(ignoreAllExceptRootDirectory, "bin/Debug", false);
      Add(ignoreAllExceptRootDirectory, "src/Program.cs", true);
      Add(ignoreAllExceptRootDirectory, "README.md", false);
      Add(ignoreNestedFilesAndDirectories, "bin/Debug", false);
      Add(ignoreNestedFilesAndDirectories, "bin/Debug/net11.0", false);
      Add(ignoreNestedFilesAndDirectories, "README.md", true);
      Add(ignoreWildcardFilesAndDirectories, ".gitignore", false);
      Add(ignoreWildcardFilesAndDirectories, ".git/config", false);
      Add(ignoreWildcardFilesAndDirectories, "src/.gitignore", true);
      Add(ignoreWildcardFilesAndDirectories, "cache/file.txt", false);
      Add(ignoreWildcardFilesAndDirectories, ".cache/file.txt", false);
      Add(ignoreWildcardFilesAndDirectories, "cache.txt", true);
      Add(ignoreRoot, "bin/Debug", true);
      Add(ignoreRoot, "README.md", true);
      Add(ignoreNodeModules, "node_modules/file.txt", false);
      Add(ignoreNodeModules, "node_modules-old/file.txt", true);
      Add(ignoreBuiltInDirectories, "src/.idea/file.json", false);
      Add(ignoreBuiltInDirectories, "src/.idea-old/file.json", true);
      Add(ignoreBuiltInDirectories, "src/.vs/file.json", false);
      Add(ignoreBuiltInDirectories, "src/.vs-old/file.json", true);
      Add(ignoreAllFilesAndDirectories, "bin/Debug", false);
      Add(ignoreAllFilesAndDirectories, "obj/Debug", false);
      Add(ignoreAllFilesAndDirectories, "README.md", true);
      Add(ignoreNonRecursiveFiles, "lipsum/temp", false);
      Add(ignoreNonRecursiveFiles, "lipsum/temp.txt", false);
      Add(ignoreNonRecursiveFiles, "lipsum/lorem/temp", true);
      Add(ignoreNonRecursiveNestedFiles, "lipsum/lorem/temp", false);
      Add(ignoreNonRecursiveNestedFiles, "lipsum/lorem/temp.txt", false);
      Add(ignoreNonRecursiveNestedFiles, "lipsum/temp", true);
      Add(ignoreNonRecursiveNestedFiles, "lipsum/lorem/lipsum/temp", true);
      Add(ignoreRecursiveFiles, "lipsum.txt", false);
      Add(ignoreRecursiveFiles, "lorem/lipsum/lorem/lipsum.txt", false);
      Add(ignoreRecursiveFiles, "lorem/lipsum/lorem.txt", false);
      Add(ignoreRecursiveFiles, "lorem/lipsum.txt", false);
      Add(ignoreRecursiveFiles, "lorem/lipsum/lipsum.config", true);
      Add(ignoreRecursiveFiles, "lorem/lipsum.config", true);
      Add(ignoreRecursiveFiles, "src/.idea/../v17/../lipsum.log", false);
      Add(ignoreRecursiveFiles, "src/.vs/../v17/../lipsum.log", false);
      Add(ignoreRecursiveFiles, ".git/logs", false);
      Add(ignoreRecursiveFiles, "src/lorem/lipsum/lipsum.config", false);
      Add(ignoreRecursiveFiles, "src/lorem/lipsum.config", false);
      Add(ignoreRecursiveFiles, "src/lipsum.config", false);
      Add(ignoreRecursiveFiles, ".gitignore", true);
      Add(ignoreRecursiveFiles, ".git/HEAD", true);
      Add(ignoreRecursiveFiles, ".git/refs/heads/main", true);
      Add(ignoreRecursiveFiles, ".git/refs/heads/bugfix/gh-1119", true);
      Add(ignoreRecursiveFiles, "src/lorem/temp", true);
      Add(ignoreRecursiveFiles, "lipsum.config", true);
      Add(ignoreSingleCharacterFiles, "temp", false);
      Add(ignoreSingleCharacterFiles, "temp1", false);
      Add(ignoreSingleCharacterFiles, "temp12", true);
      Add(ignoreSingleCharacterFiles, "lipsum/temp", true);
      Add(ignoreExceptionFiles, "CODE_OF_CONDUCT.md", false);
      Add(ignoreExceptionFiles, "README-secret.md", false);
      Add(ignoreExceptionFiles, "README.md", true);
      Add(ignoreCurrentDirectory, "README.md", true);
      Add(ignoreCurrentDirectoryFilesAndDirectories, "bin/Debug", false);
      Add(ignoreCurrentDirectoryFilesAndDirectories, "src/obj/Debug", false);
      Add(ignoreCurrentDirectoryFilesAndDirectories, "src/temp/file.txt", false);
      Add(ignoreCurrentDirectoryFilesAndDirectories, "my dir/file.txt", false);
      Add(ignoreCurrentDirectoryFilesAndDirectories, "src/bin/Debug", true);
      Add(ignoreCurrentDirectoryFilesAndDirectories, "README.md", true);
      Add(ignoreAllCurrentDirectoryFilesAndDirectories, "bin/Debug", false);
      Add(ignoreAllCurrentDirectoryFilesAndDirectories, "README.md", true);
      Add(ignoreAllCurrentDirectoryFilesAndDirectories, "LICENSE", true);
      Add(ignoreAllCurrentDirectoryFilesAndDirectories, "my dir/file.txt", true);
    }
  }
}
