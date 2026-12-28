using AuroCI.Core.Templates.DotNet;

namespace AuroCI.Core.Templates.Python;

public class PythonDjangoTemplate : BaseTemplate
{
  public override string Name => "python-django-ci.yml";
    protected override string GetYamlContent(string projectName) => $@"name: {projectName} Python Django
on:
  push:
    branches: [ ""main"" ]
  pull_request:
    branches: [ ""main"" ]

jobs:
  build:
    runs-on: ubuntu-latest  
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
      run: pytest || [ $? -eq 5 ]
      
    - name: Check Django version
      run: python -m django --version";
}