-- Tables of the ToDoDB database (identical locally and in Clever Cloud).
-- In Clever Cloud: open the database in phpMyAdmin, choose the SQL tab, paste this and click "Go".
-- (Clever Cloud already created the database itself, so only the CREATE TABLE commands are needed.)

-- Local only (MySQL Workbench) - create the database first:
-- CREATE DATABASE IF NOT EXISTS ToDoDB;
-- USE ToDoDB;

CREATE TABLE IF NOT EXISTS Items (
    Id INT NOT NULL AUTO_INCREMENT,
    Name VARCHAR(100) NULL,
    IsComplete TINYINT(1) NULL,
    PRIMARY KEY (Id)
) DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- JWT challenge: users table (the password is stored hashed).
CREATE TABLE IF NOT EXISTS Users (
    Id INT NOT NULL AUTO_INCREMENT,
    Username VARCHAR(100) NOT NULL,
    Password VARCHAR(255) NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY Username (Username)
) DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;
