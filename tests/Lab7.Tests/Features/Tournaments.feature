@BDD

Feature: Tournament lifecycle

  Scenario Outline: Creating a tournament with a supported format
    Given a new isolated database
    When I create a "<format>" tournament with 4 players
    Then there are 4 registered participants
    And the bracket contains scheduled matches

    Examples:
      | format            |
      | SingleElimination |
      | DoubleElimination |
      | RoundRobin        |

  Scenario Outline: Every pair plays exactly once in round robin
    Given a new isolated database
    When I create a "RoundRobin" tournament with <count> players
    Then there are <matches> different matches

    Examples:
      | count | matches |
      | 2     | 1       |
      | 3     | 3       |
      | 5     | 10      |
      | 6     | 15      |
      | 8     | 28      |

  Scenario: A win changes ratings and tournament points
    Given a "RoundRobin" tournament with 2 players
    When the first player wins the next match with score "3:1"
    Then the winner rating is 1025 and the loser rating is 975
    And the winner has 1 tournament point
    And the saved score is "3:1"

  Scenario Outline: Clearing a result restores ratings
    Given a "<format>" tournament with 4 players
    When the first player wins the next match with score "3:1"
    And I clear that result
    Then every player has rating 1000
    And no participant has tournament points
    And that match is scheduled again

    Examples:
      | format            |
      | SingleElimination |
      | DoubleElimination |
      | RoundRobin        |

  Scenario: The same player cannot be added twice
    Given a "RoundRobin" tournament with 2 players
    When I add an existing participant again
    Then the operation is rejected without changing the participant list

  Scenario: Results survive reopening the database
    Given a "RoundRobin" tournament with 2 players
    When the first player wins the next match with score "5:2"
    And I reopen the database
    Then the saved score is "5:2"
    And the winner has 1 tournament point

  Scenario Outline: Double elimination reaches the final with an incomplete bracket
    Given a "DoubleElimination" tournament with <count> players
    When I play all available matches
    Then the grand final is finished
    And the sum of player ratings is unchanged

    Examples:
      | count |
      | 2     |
      | 3     |
      | 5     |

  Scenario: A free pass does not award rating or points
    Given a "SingleElimination" tournament with 3 players
    Then the bracket contains a free pass
    And every player has rating 1000
    And no participant has tournament points

  Scenario: A failed transaction leaves no player behind
    Given a new isolated database
    When I register a player in an uncommitted transaction
    Then the player registry is empty
