using AuroCI.Core.Templates.DotNet;

namespace AuroCI.Core.Templates.Python;

public abstract class PythonLibraryTemplate : BaseTemplate
{
    public override string Name => "python-library-ci.yml";
    
    protected override string GetYamlContent(string projectName) => $@"name: {projectName} Python CI
on:
  push:
    branches: [ ""main"" ]
  pull_request:
    branches: [ ""main"" ]

jobs:
  build:
    strategy:
      fail-fast: false
      matrix:
        os: [ubuntu-latest, windows-latest, macos-latest]
    runs-on: ${{{{ matrix.os }}}}
    
    steps:
    - uses: actions/checkout@v4
    
    - uses: actions/setup-python@v5
      with:
        python-version: '3.12'
        cache: 'pip'
        
    - name: Install dependencies
      run: pip install -r requirements.txt pytest
      
    - name: Run tests
      # Exit code 5 means that no tests were found, so it does not fail the job.
      shell: bash
      run: pytest || [ $? -eq 5 ]";
}